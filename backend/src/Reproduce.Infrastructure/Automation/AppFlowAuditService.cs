using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Automation;

public interface IAppFlowAuditJobStore
{
    Guid CreateJob(Guid organizationId, string initialProgress);
    void UpdateProgress(Guid jobId, string message);
    void CompleteJob(Guid jobId, AppFlowAuditReportDto report);
    void FailJob(Guid jobId, string errorMessage);
    AppFlowAuditJobDto? GetJob(Guid jobId, Guid organizationId);
}

public sealed class AppFlowAuditJobStore : IAppFlowAuditJobStore
{
    private sealed class Entry
    {
        public Guid OrganizationId { get; init; }
        public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
        public string Status { get; set; } = "Running";
        public string? ProgressMessage { get; set; }
        public string? ErrorMessage { get; set; }
        public AppFlowAuditReportDto? Report { get; set; }
    }

    private readonly ConcurrentDictionary<Guid, Entry> _jobs = new();

    public Guid CreateJob(Guid organizationId, string initialProgress)
    {
        PruneOld();
        var id = Guid.NewGuid();
        _jobs[id] = new Entry { OrganizationId = organizationId, ProgressMessage = initialProgress };
        return id;
    }

    public void UpdateProgress(Guid jobId, string message)
    {
        if (_jobs.TryGetValue(jobId, out var e)) e.ProgressMessage = message;
    }

    public void CompleteJob(Guid jobId, AppFlowAuditReportDto report)
    {
        if (_jobs.TryGetValue(jobId, out var e))
        {
            e.Status = "Completed";
            e.ProgressMessage = "Audit complete";
            e.Report = report;
        }
    }

    public void FailJob(Guid jobId, string errorMessage)
    {
        if (_jobs.TryGetValue(jobId, out var e))
        {
            e.Status = "Failed";
            e.ErrorMessage = errorMessage;
        }
    }

    public AppFlowAuditJobDto? GetJob(Guid jobId, Guid organizationId)
    {
        if (!_jobs.TryGetValue(jobId, out var e) || e.OrganizationId != organizationId) return null;
        return new AppFlowAuditJobDto(jobId, e.Status, e.ProgressMessage, e.ErrorMessage, e.Report);
    }

    private void PruneOld()
    {
        var cutoff = DateTime.UtcNow.AddHours(-1);
        foreach (var kv in _jobs)
        {
            if (kv.Value.CreatedAt < cutoff) _jobs.TryRemove(kv.Key, out _);
        }
    }
}

public interface IAppFlowAuditService
{
    Task<AppFlowAuditReportDto> RunAppFlowAuditAsync(Guid organizationId, RunAppFlowAuditRequest req, CancellationToken ct = default, Action<string>? onProgress = null);
}

public class AppFlowAuditService : IAppFlowAuditService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<AppFlowAuditService> _logger;

    public AppFlowAuditService(IApplicationDbContext db, ILogger<AppFlowAuditService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<AppFlowAuditReportDto> RunAppFlowAuditAsync(
        Guid organizationId,
        RunAppFlowAuditRequest req,
        CancellationToken ct = default,
        Action<string>? onProgress = null)
    {
        if (!req.ConfirmAuthorized)
            throw new AppException("Explicit authorization confirmation is required before running an application flow audit.");

        if (!Uri.TryCreate(req.TargetUrl, UriKind.Absolute, out var targetUri))
            throw new AppException("A valid absolute TargetUrl is required.");

        var env = await _db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == req.EnvironmentId && e.ProjectId == req.ProjectId && e.OrganizationId == organizationId, ct)
            ?? throw new NotFoundException("Target environment not found.");

        if (env.Type == EnvironmentType.Production || !env.AllowBreakerTesting)
            throw new ForbiddenException("Automated testing is disabled on Production environments.");

        var issues = new List<AppFlowIssueDto>();
        var clickChecks = new List<AppFlowClickCheckDto>();
        var navChecks = new List<AppFlowNavCheckDto>();
        var responsiveChecks = new List<AppFlowResponsiveCheckDto>();
        var formChecks = new List<AppFlowFormCheckDto>();
        var syncChecks = new List<AppFlowSyncCheckDto>();
        var consoleErrors = new List<string>();
        var apiErrors = new List<string>();

        IPlaywright playwright;
        IBrowser browser;
        try
        {
            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Args = new[] { "--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage", "--disable-gpu", "--disable-software-rasterizer", "--no-zygote" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Playwright Chromium launch failed during AppFlowAudit");
            throw new AppException($"Automated browser failed to start: {ex.Message}");
        }

        using var _pw = playwright;
        await using var _br = browser;
        try
        {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1440, Height = 900 } });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(12000);

        int reqCounter = 0;
        int errCounter = 0;
        var last404WasFavicon = false;
        page.Request += (_, _) => reqCounter++;
        page.Response += (_, resp) =>
        {
            var url = resp?.Url ?? string.Empty;
            if (resp is not null && resp.Status >= 400)
            {
                if (url.Contains("favicon.ico", StringComparison.OrdinalIgnoreCase))
                {
                    last404WasFavicon = true;
                    return;
                }
                last404WasFavicon = false;
                errCounter++;
                apiErrors.Add($"{resp.Status} {resp.Request?.Method ?? "GET"} {url}");
            }
        };
        page.PageError += (_, msg) => consoleErrors.Add($"PageError: {msg}");
        page.Console += (_, msg) =>
        {
            if (msg.Type == "error")
            {
                var txt = msg.Text ?? string.Empty;
                if (last404WasFavicon && txt.Contains("404", StringComparison.OrdinalIgnoreCase) && errCounter == 0)
                    return;
                consoleErrors.Add($"ConsoleError: {txt}");
            }
        };

        var loggedIn = await PerformPreLoginAsync(page, req.PreLogin, req.TargetUrl);

        try
        {
            if (!loggedIn)
            {
                await page.GotoAsync(req.TargetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 25000 });
            }
            try { await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new PageWaitForLoadStateOptions { Timeout = 4000 }); } catch { }
            await page.WaitForTimeoutAsync(1000);
        }
        catch (Exception ex)
        {
            throw new AppException($"Could not load target URL '{req.TargetUrl}': {ex.Message}");
        }

        var visitedPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { page.Url };
        int viewsAudited = 1;
        var testedControlKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var auditDeadline = DateTime.UtcNow.AddSeconds(170);
        var initialKpiSnapshot = req.TestDataSync ? await CaptureKpiSnapshotAsync(page) : string.Empty;

        // 1. Multi-View Click Actions & Forms Audit (audits landing view + every sidebar/nav view inside the SPA)
        if (req.TestClicks)
        {
            onProgress?.Invoke("Auditing landing view controls & forms...");
            var landingDeadline = DateTime.UtcNow.AddSeconds(45);
            await AuditCurrentViewControlsAsync(
                page, "Landing", Math.Clamp(req.MaxClicksPerPage, 1, 25),
                excludeSidebarNav: true, testedControlKeys, clickChecks, formChecks, issues,
                () => reqCounter, () => errCounter, landingDeadline < auditDeadline ? landingDeadline : auditDeadline, ct);

            var navButtonsJson = await page.EvaluateAsync<string>(@"() => {
                const out = [];
                const els = Array.from(document.querySelectorAll('aside button, nav button, [class*=""sidebar"" i] button, [role=""navigation""] button'));
                for (let i = 0; i < els.length; i++) {
                    const el = els[i];
                    const r = el.getBoundingClientRect();
                    if (r.width <= 0 || r.height <= 0) continue;
                    const txt = (el.innerText || el.getAttribute('aria-label') || '').trim();
                    if (!txt || /logout|sign.?out|delete|remove|dark|light|theme/i.test(txt)) continue;
                    const isActive = el.getAttribute('aria-current') === 'page'
                        || el.getAttribute('aria-selected') === 'true'
                        || el.getAttribute('data-state') === 'active'
                        || /bg-sidebar-accent|font-medium/i.test(el.className || '');
                    if (i === 0 && isActive) continue;
                    out.push({ index: i, text: txt.slice(0, 60) });
                }
                return JSON.stringify(out);
            }");
            var navButtons = JsonSerializer.Deserialize<List<NavButtonCandidate>>(navButtonsJson ?? "[]", JsonOpts) ?? new List<NavButtonCandidate>();

            foreach (var nb in navButtons.Take(Math.Clamp(req.MaxPages, 1, 12)))
            {
                if (ct.IsCancellationRequested || DateTime.UtcNow >= auditDeadline) break;
                onProgress?.Invoke($"Auditing view: {nb.Text}...");
                var sw = Stopwatch.StartNew();
                var beforeUrl = page.Url;
                var beforeSig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('*').length");
                var beforeReq = reqCounter;
                var beforeErr = errCounter;

                try
                {
                    var navLoc = page.Locator("aside button, nav button, [class*='sidebar' i] button, [role='navigation'] button").Nth(nb.Index);
                    await navLoc.ClickAsync(new LocatorClickOptions { Timeout = 4000 });
                    await page.WaitForTimeoutAsync(350);
                    sw.Stop();

                    var afterSig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('*').length");
                    var urlChanged = !string.Equals(beforeUrl, page.Url, StringComparison.OrdinalIgnoreCase);
                    var domChanged = beforeSig != afterSig;
                    var netCount = reqCounter - beforeReq;
                    var httpErrs = errCounter - beforeErr;
                    var worked = urlChanged || domChanged || netCount > 0;
                    if (worked) viewsAudited++;

                    clickChecks.Add(new AppFlowClickCheckDto(
                        $"{page.Url} [{nb.Text}]", "nav-button", nb.Text, $"nav:{nb.Text}", $"Open '{nb.Text}'",
                        worked ? $"Opened view (dom={domChanged}, net={netCount})" : "Already active view",
                        httpErrs > 0 ? "Failed" : "Passed",
                        urlChanged, domChanged, netCount, httpErrs, sw.ElapsedMilliseconds));

                    await AuditCurrentViewControlsAsync(
                        page, nb.Text, Math.Clamp(req.MaxClicksPerPage, 1, 25),
                        excludeSidebarNav: true, testedControlKeys, clickChecks, formChecks, issues,
                        () => reqCounter, () => errCounter, auditDeadline, ct);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    clickChecks.Add(new AppFlowClickCheckDto(
                        beforeUrl, "nav-button", nb.Text, $"nav:{nb.Text}", $"Open '{nb.Text}'",
                        $"Click failed: {ex.Message}", "Warning", false, false, 0, 0, sw.ElapsedMilliseconds));
                }
            }
        }

        // 2. Navigation & Route Transitions Audit (click actual links so SPA routers work)
        if (req.TestNavigation)
        {
            var linksJson = await page.EvaluateAsync<string>(@"() => {
                const origin = location.origin;
                const seen = new Set();
                const out = [];
                const els = Array.from(document.querySelectorAll('a[href]'));
                for (let i = 0; i < els.length; i++) {
                    const a = els[i];
                    const r = a.getBoundingClientRect();
                    if (r.width <= 0 || r.height <= 0) continue;
                    const href = a.getAttribute('href') || '';
                    if (!href || href.startsWith('#') || href.startsWith('mailto:') || href.startsWith('tel:')) continue;
                    let abs;
                    try { abs = new URL(href, location.href).href; } catch { continue; }
                    if (!abs.startsWith(origin) || seen.has(abs)) continue;
                    const txt = (a.innerText || a.getAttribute('aria-label') || href).trim();
                    if (/logout|sign.?out|delete|remove/i.test(txt + ' ' + href)) continue;
                    seen.add(abs);
                    out.push({ index: i, text: txt.slice(0, 60), url: abs });
                }
                return JSON.stringify(out.slice(0, 12));
            }");
            var links = JsonSerializer.Deserialize<List<NavCandidate>>(linksJson ?? "[]", JsonOpts) ?? new List<NavCandidate>();

            foreach (var link in (links ?? new List<NavCandidate>()).Take(Math.Clamp(req.MaxPages, 1, 12)))
            {
                if (ct.IsCancellationRequested) break;
                var srcUrl = page.Url;
                var beforeErr = errCounter;
                try
                {
                    await page.Locator("a[href]").Nth(link.Index).ClickAsync(new LocatorClickOptions { Timeout = 5000 });
                    await page.WaitForTimeoutAsync(700);
                    var textLen = await page.EvaluateAsync<int>("() => (document.body?.innerText || '').trim().length");
                    var newHttpErrs = errCounter - beforeErr;
                    visitedPages.Add(page.Url);

                    bool backOk = false;
                    try
                    {
                        await page.GoBackAsync(new PageGoBackOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 8000 });
                        await page.WaitForTimeoutAsync(300);
                        backOk = page.Url != link.Url || link.Url == srcUrl;
                        await page.GoForwardAsync(new PageGoForwardOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 8000 });
                        await page.WaitForTimeoutAsync(300);
                    }
                    catch { backOk = false; }

                    var ok = newHttpErrs == 0 && textLen > 20;
                    navChecks.Add(new AppFlowNavCheckDto(
                        srcUrl, page.Url, link.Text, newHttpErrs > 0 ? 404 : 200, textLen, backOk,
                        ok ? "Passed" : "Failed",
                        ok ? $"Loaded ({textLen} chars)" : $"Error or blank page ({newHttpErrs} HTTP errors, {textLen} chars)"));

                    if (!ok)
                    {
                        issues.Add(new AppFlowIssueDto(
                            "Broken Navigation", newHttpErrs > 0 ? "High" : "Medium", page.Url,
                            link.Text, $"Click '{link.Text}'",
                            "Page renders content without HTTP errors",
                            $"{newHttpErrs} HTTP error(s), rendered {textLen} chars",
                            new[] { $"Open {srcUrl}", $"Click link '{link.Text}'", "Observe blank or error response." }));
                    }
                }
                catch (Exception ex)
                {
                    navChecks.Add(new AppFlowNavCheckDto(srcUrl, link.Url, link.Text, 0, 0, false, "Failed", ex.Message));
                    issues.Add(new AppFlowIssueDto(
                        "Navigation Timeout / Error", "High", link.Url, link.Text,
                        $"Click '{link.Text}'", "Page loads cleanly", ex.Message,
                        new[] { $"Open {srcUrl}", $"Click '{link.Text}'", $"Navigation failed: {ex.Message}" }));
                }
            }
        }

        // 3. Responsive & UI Layout Audit (Desktop + Mobile)
        if (req.TestResponsiveAndUi)
        {
            foreach (var vp in new[] { (Name: "Desktop 1440×900", W: 1440, H: 900), (Name: "Mobile 390×844", W: 390, H: 844) })
            {
                await page.SetViewportSizeAsync(vp.W, vp.H);
                await page.WaitForTimeoutAsync(300);
                var dimsJson = await page.EvaluateAsync<string>("() => JSON.stringify({ scrollWidth: document.documentElement?.scrollWidth || 0, innerWidth: window.innerWidth || 0 })");
                var dims = JsonSerializer.Deserialize<ViewportDims>(dimsJson ?? "{}", JsonOpts) ?? new ViewportDims { ScrollWidth = vp.W, InnerWidth = vp.W };
                var overflow = dims.ScrollWidth > dims.InnerWidth + 2;
                responsiveChecks.Add(new AppFlowResponsiveCheckDto(page.Url, vp.Name, dims.ScrollWidth, dims.InnerWidth, overflow, overflow ? "Failed" : "Passed"));
                if (overflow)
                {
                    issues.Add(new AppFlowIssueDto(
                        "UI Horizontal Overflow", "Low", page.Url, vp.Name,
                        $"Resize viewport to {vp.Name}", "Content fits within viewport width",
                        $"scrollWidth ({dims.ScrollWidth}px) exceeds innerWidth ({dims.InnerWidth}px)",
                        new[] { $"Open {page.Url}", $"Set viewport to {vp.W}x{vp.H}", "Scroll horizontally and observe overflow." }));
                }
            }
        }

        // 4. Data Sync & Rendering Integrity Check (including cross-page KPI sync if forms were submitted)
        if (req.TestDataSync)
        {
            onProgress?.Invoke("Verifying cross-page data sync & rendering...");
            if (formChecks.Any(f => f.Status == "Passed"))
            {
                try
                {
                    var homeNav = page.Locator("aside button, nav button, [class*='sidebar' i] button, [role='navigation'] button").First;
                    if (await homeNav.CountAsync() > 0 && await homeNav.IsVisibleAsync())
                    {
                        await homeNav.ClickAsync(new LocatorClickOptions { Timeout = 3000 });
                        await page.WaitForTimeoutAsync(500);
                    }
                    else
                    {
                        await page.GotoAsync(req.TargetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 10000 });
                        await page.WaitForTimeoutAsync(500);
                    }
                    var afterKpiSnapshot = await CaptureKpiSnapshotAsync(page);
                    var synced = !string.IsNullOrEmpty(initialKpiSnapshot) && initialKpiSnapshot != afterKpiSnapshot;
                    syncChecks.Add(new AppFlowSyncCheckDto(
                        "Form Submit → Overview / Dashboard Sync",
                        initialKpiSnapshot,
                        afterKpiSnapshot,
                        synced,
                        synced ? "Passed" : "Warning",
                        synced ? "Dashboard/Overview metrics updated after form submission" : "Dashboard metrics unchanged after form submission"));
                }
                catch { /* best effort cross-page sync check */ }
            }

            var badTokens = await page.EvaluateAsync<List<string>>(@"() => {
                const txt = document.body?.innerText || '';
                const hits = [];
                if (/\bNaN\b/.test(txt)) hits.push('NaN value rendered');
                if (/\[object Object\]/.test(txt)) hits.push('[object Object] rendered');
                if (/\bundefined\b/.test(txt)) hits.push('undefined text rendered');
                return hits;
            }");

            foreach (var hit in badTokens ?? new List<string>())
            {
                issues.Add(new AppFlowIssueDto(
                    "Data Sync / Calculation Defect", "High", page.Url, "Page Content",
                    "Inspect rendered cards and values", "All numeric/text bindings render valid data",
                    hit,
                    new[] { $"Open {page.Url}", $"Observe '{hit}' displayed in UI." }));
            }
        }

        if (consoleErrors.Count > 0)
        {
            issues.Add(new AppFlowIssueDto(
                "Console / Runtime JS Error", "High", page.Url, "Browser Console",
                "Execute page flows", "Zero uncaught JS or console errors",
                string.Join(" | ", consoleErrors.Take(3)),
                new[] { $"Open {req.TargetUrl}", "Run click and navigation flows", "Check browser DevTools Console." }));
        }

        // 5. Safe Final Logout Check (only run at the very end when PreLogin was used)
        bool logoutTested = false;
        if (loggedIn && DateTime.UtcNow < auditDeadline)
        {
            onProgress?.Invoke("Testing final sign-out flow...");
            logoutTested = await TestFinalLogoutAsync(page, clickChecks);
        }

        return new AppFlowAuditReportDto(
            req.TargetUrl,
            DateTime.UtcNow,
            Math.Max(visitedPages.Count, viewsAudited),
            clickChecks.Count,
            clickChecks.Count(c => c.Status == "Passed"),
            clickChecks.Count(c => c.Status == "Warning"),
            navChecks.Count(n => n.Status == "Passed"),
            navChecks.Count(n => n.Status == "Failed"),
            responsiveChecks.Count(r => r.HasHorizontalOverflow),
            apiErrors.Count,
            consoleErrors.Count,
            formChecks.Count,
            logoutTested,
            issues,
            clickChecks,
            navChecks,
            responsiveChecks,
            formChecks,
            syncChecks);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AppFlowAudit failed for {TargetUrl}", req.TargetUrl);
            var frame = ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("AppFlowAuditService"))?.Trim()
                ?? ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim();
            throw new AppException($"App audit failed ({ex.GetType().Name}): {ex.Message}" + (frame is not null ? $" [{frame}]" : ""));
        }
    }

    private static async Task AuditCurrentViewControlsAsync(
        IPage page,
        string viewLabel,
        int maxClicks,
        bool excludeSidebarNav,
        HashSet<string> testedControlKeys,
        List<AppFlowClickCheckDto> clickChecks,
        List<AppFlowFormCheckDto> formChecks,
        List<AppFlowIssueDto> issues,
        Func<int> getReqCount,
        Func<int> getErrCount,
        DateTime auditDeadline,
        CancellationToken ct)
    {
        var clickablesJson = await page.EvaluateAsync<string>(@"(excludeNav) => {
            const out = [];
            const els = Array.from(document.querySelectorAll('button, [role=""button""], [role=""tab""]'));
            for (let i = 0; i < els.length; i++) {
                const el = els[i];
                const r = el.getBoundingClientRect();
                if (r.width <= 0 || r.height <= 0) continue;
                if (excludeNav && el.closest('aside, nav, [class*=""sidebar"" i], [role=""navigation""]')) continue;
                const txt = (el.innerText || el.getAttribute('aria-label') || el.getAttribute('title') || '').trim();
                if (/logout|sign.?out|delete|remove|destroy|reset/i.test(txt)) continue;
                const idSel = el.id ? '#' + CSS.escape(el.id) : null;
                const disabled = el.hasAttribute('disabled') || el.getAttribute('aria-disabled') === 'true';
                const isActive = el.getAttribute('aria-current') === 'page'
                    || el.getAttribute('aria-selected') === 'true'
                    || el.getAttribute('data-state') === 'active'
                    || el.classList.contains('active');
                out.push({
                    index: i,
                    type: el.getAttribute('role') || el.tagName.toLowerCase(),
                    text: (txt || 'Button #' + (i + 1)).slice(0, 60),
                    selector: idSel || `${el.tagName.toLowerCase()}:nth-of-type(${i + 1})`,
                    disabled,
                    isActive
                });
            }
            return JSON.stringify(out);
        }", excludeSidebarNav);
        var clickables = JsonSerializer.Deserialize<List<ClickCandidate>>(clickablesJson ?? "[]", JsonOpts) ?? new List<ClickCandidate>();

        int testedInView = 0;
        foreach (var c in clickables)
        {
            if (ct.IsCancellationRequested || testedInView >= maxClicks || DateTime.UtcNow >= auditDeadline) break;
            var key = $"{viewLabel}|{c.Text}|{c.Selector}";
            if (!testedControlKeys.Add(key)) continue;
            testedInView++;

            var sw = Stopwatch.StartNew();
            var beforeUrl = page.Url;
            var beforeSig = await page.EvaluateAsync<string>("() => (document.documentElement.getAttribute('data-theme') || '') + '|' + document.documentElement.className + '|' + document.body.innerText.length + '|' + document.querySelectorAll('*').length + '|' + (document.querySelector('[role=\"dialog\"], .modal')?.innerHTML.length || 0)");
            var beforeReq = getReqCount();
            var beforeErr = getErrCount();

            var elementText = c.Text ?? string.Empty;
            if (c.Disabled)
            {
                sw.Stop();
                clickChecks.Add(new AppFlowClickCheckDto(
                    $"{beforeUrl} [{viewLabel}]", c.Type, elementText, c.Selector, "Verify disabled state",
                    "Control is properly disabled", "Passed", false, false, 0, 0, sw.ElapsedMilliseconds));
                continue;
            }

            try
            {
                var safeText = Regex.Replace(elementText, @"\s+", " ").Trim().Replace("\"", "\\\"");
                var locator = !string.IsNullOrEmpty(c.Selector) && c.Selector.StartsWith("#")
                    ? page.Locator(c.Selector).First
                    : !string.IsNullOrEmpty(safeText)
                        ? page.Locator($"button:has-text(\"{safeText}\"):visible, [role='button']:has-text(\"{safeText}\"):visible, [role='tab']:has-text(\"{safeText}\"):visible").First
                        : page.Locator("button, [role='button'], [role='tab']").Nth(c.Index);
                if (await locator.CountAsync() == 0)
                    locator = page.Locator("button, [role='button'], [role='tab']").Nth(c.Index);
                if (!await locator.IsVisibleAsync())
                    continue;
                await locator.ClickAsync(new LocatorClickOptions { Timeout = 3500 });
                await page.WaitForTimeoutAsync(180);
                sw.Stop();

                var afterUrl = page.Url;
                var afterSig = await page.EvaluateAsync<string>("() => (document.documentElement.getAttribute('data-theme') || '') + '|' + document.documentElement.className + '|' + document.body.innerText.length + '|' + document.querySelectorAll('*').length + '|' + (document.querySelector('[role=\"dialog\"], [role=\"menu\"], .modal')?.innerHTML.length || 0)");
                var urlChanged = !string.Equals(beforeUrl, afterUrl, StringComparison.OrdinalIgnoreCase);
                var domChanged = beforeSig != afterSig;
                var netCount = getReqCount() - beforeReq;
                var httpErrs = getErrCount() - beforeErr;

                var worked = urlChanged || domChanged || netCount > 0;
                var status = httpErrs > 0 ? "Failed" : (worked || c.IsActive) ? "Passed" : "Warning";
                var outcome = httpErrs > 0
                    ? $"Triggered {httpErrs} HTTP error(s)"
                    : worked
                        ? $"Responded (url={urlChanged}, dom={domChanged}, net={netCount})"
                        : c.IsActive
                            ? "Already active tab/navigation item"
                            : "No visible UI, URL, or network response";

                clickChecks.Add(new AppFlowClickCheckDto(
                    $"{beforeUrl} [{viewLabel}]", c.Type, elementText, c.Selector, $"Click '{elementText}'",
                    outcome, status, urlChanged, domChanged, netCount, httpErrs, sw.ElapsedMilliseconds));

                if (httpErrs > 0)
                {
                    issues.Add(new AppFlowIssueDto(
                        "API Failure on Click", "High", $"{beforeUrl} [{viewLabel}]", elementText,
                        $"Click '{elementText}' ({c.Selector})", "Action succeeds without 4xx/5xx errors",
                        outcome,
                        new[] { $"Open {viewLabel}", $"Click '{elementText}'", "Observe HTTP >= 400 response in network tab." }));
                }
                else if (!worked && !c.IsActive)
                {
                    issues.Add(new AppFlowIssueDto(
                        "Dead / Unresponsive Control", "Medium", $"{beforeUrl} [{viewLabel}]", elementText,
                        $"Click '{elementText}' ({c.Selector})", "Click triggers navigation, UI state change, or API request",
                        "Click produced no observable DOM, URL, or network change",
                        new[] { $"Open {viewLabel}", $"Click '{elementText}'", "Observe no reaction." }));
                }

                await TestOpenFormAndReactionsAsync(page, $"{viewLabel}: {c.Text}", formChecks, issues, getReqCount, getErrCount);

                try
                {
                    var hasOverlay = await page.EvaluateAsync<bool>(@"() =>
                        getComputedStyle(document.body).pointerEvents === 'none'
                        || getComputedStyle(document.documentElement).pointerEvents === 'none'
                        || !!document.querySelector('[role=""dialog""], [role=""menu""], [data-radix-popper-content-wrapper]')");
                    if (hasOverlay)
                    {
                        await page.Keyboard.PressAsync("Escape");
                        await page.WaitForTimeoutAsync(150);
                    }
                    else if (domChanged && !urlChanged)
                    {
                        // Dismiss custom Angular/React header dropdowns that close on outside click
                        await page.Mouse.ClickAsync(2, 2);
                        await page.WaitForTimeoutAsync(100);
                    }
                }
                catch { /* best effort */ }

                if (urlChanged)
                {
                    try
                    {
                        await page.GoBackAsync(new PageGoBackOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 6000 });
                        await page.WaitForTimeoutAsync(300);
                    }
                    catch { /* best effort */ }
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                clickChecks.Add(new AppFlowClickCheckDto(
                    $"{beforeUrl} [{viewLabel}]", c.Type, elementText, c.Selector, $"Click '{elementText}'",
                    $"Click failed: {ex.Message}", "Warning", false, false, 0, 0, sw.ElapsedMilliseconds));
            }
        }
    }

    private static async Task TestOpenFormAndReactionsAsync(
        IPage page,
        string triggerText,
        List<AppFlowFormCheckDto> formChecks,
        List<AppFlowIssueDto> issues,
        Func<int> getReqCount,
        Func<int> getErrCount)
    {
        try
        {
            var container = page.Locator("[role='dialog']:visible, .modal:visible").First;
            var hasDialog = await container.CountAsync() > 0;
            if (!hasDialog)
            {
                container = page.Locator("form:visible").First;
                if (await container.CountAsync() == 0) return;
                if (formChecks.Any(f => f.PageUrl == page.Url && f.FormTrigger == "In-Page Form")) return;
                triggerText = $"{triggerText} (Form)";
            }

            var inputs = container.Locator("input:not([type='hidden']):not([disabled]):visible, textarea:not([disabled]):visible, select:not([disabled]):visible");
            var fieldCount = await inputs.CountAsync();
            if (fieldCount == 0) return;

            var sw = Stopwatch.StartNew();
            var submitBtn = container.Locator("button[type='submit']:visible, input[type='submit']:visible, button:has-text('Save'):visible, button:has-text('Create'):visible, button:has-text('Add'):visible, button:has-text('Submit'):visible").Last;
            if (await submitBtn.CountAsync() == 0) return;

            // 1. Empty submit reaction check
            var beforeEmptyErrs = getErrCount();
            var beforeEmptySig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('[aria-invalid=\"true\"], .error, .text-red-500, .text-destructive').length");
            try { await submitBtn.ClickAsync(new LocatorClickOptions { Timeout = 2500 }); } catch { }
            await page.WaitForTimeoutAsync(220);
            var afterEmptySig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('[aria-invalid=\"true\"], .error, .text-red-500, .text-destructive').length");
            var emptyHttpErrs = getErrCount() - beforeEmptyErrs;
            var stillOpenAfterEmpty = hasDialog ? await page.Locator("[role='dialog']:visible, .modal:visible").CountAsync() > 0 : true;
            var emptyReaction = emptyHttpErrs > 0
                ? $"HTTP error ({emptyHttpErrs}) on empty submit"
                : !stillOpenAfterEmpty
                    ? "Closed without required validation"
                    : beforeEmptySig != afterEmptySig
                        ? "Validation feedback shown"
                        : "Blocked / stayed open";

            // 2. Fill realistic values and test submit reaction
            for (int i = 0; i < Math.Min(fieldCount, 12); i++)
            {
                var el = inputs.Nth(i);
                var tag = (await el.EvaluateAsync<string>("e => e.tagName.toLowerCase()")) ?? "input";
                var type = (await el.GetAttributeAsync("type") ?? "text").ToLowerInvariant();
                var nameHint = ((await el.GetAttributeAsync("name")) + " " + (await el.GetAttributeAsync("placeholder")) + " " + (await el.GetAttributeAsync("aria-label"))).ToLowerInvariant();

                try
                {
                    if (tag == "select")
                    {
                        var val = await el.EvaluateAsync<string>("s => { const o = Array.from(s.options).find(x => x.value && !x.disabled); return o ? o.value : ''; }");
                        if (!string.IsNullOrEmpty(val)) await el.SelectOptionAsync(val);
                    }
                    else if (type == "checkbox" || type == "radio")
                    {
                        await el.CheckAsync(new LocatorCheckOptions { Timeout = 1500 });
                    }
                    else if (type == "number" || nameHint.Contains("amount") || nameHint.Contains("balance") || nameHint.Contains("price") || nameHint.Contains("limit"))
                    {
                        await el.FillAsync("150");
                    }
                    else if (type == "email" || nameHint.Contains("email"))
                    {
                        await el.FillAsync("qa.audit@example.com");
                    }
                    else if (type == "date")
                    {
                        await el.FillAsync(DateTime.UtcNow.ToString("yyyy-MM-dd"));
                    }
                    else
                    {
                        await el.FillAsync("QA Audit Test");
                    }
                }
                catch { /* skip readonly/custom controls */ }
            }

            // Also select custom Radix combobox or button-grid options (e.g. Category pickers) inside the dialog
            try
            {
                var combo = container.Locator("[role='combobox']:visible").First;
                if (await combo.CountAsync() > 0)
                {
                    await combo.ClickAsync(new LocatorClickOptions { Timeout = 1500 });
                    await page.WaitForTimeoutAsync(150);
                    var opt = page.Locator("[role='option']:visible").First;
                    if (await opt.CountAsync() > 0) await opt.ClickAsync(new LocatorClickOptions { Timeout = 1500 });
                }

                var pickerBtns = container.Locator("button[type='button']:visible:not(:has-text('Cancel')):not(:has-text('Close')):not(:has-text('Save')):not(:has-text('Create')):not(:has-text('Add')):not(:has-text('Submit'))");
                var pickerCount = await pickerBtns.CountAsync();
                if (pickerCount >= 3)
                {
                    await pickerBtns.First.ClickAsync(new LocatorClickOptions { Timeout = 1500 });
                    await page.WaitForTimeoutAsync(120);
                }
            }
            catch { /* best effort custom picker selection */ }

            var beforeReq = getReqCount();
            var beforeErr = getErrCount();
            var beforeValidSig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('*').length");
            try { await submitBtn.ClickAsync(new LocatorClickOptions { Timeout = 3000 }); } catch { }
            await page.WaitForTimeoutAsync(400);
            sw.Stop();

            var afterValidSig = await page.EvaluateAsync<string>("() => document.body.innerText.length + '|' + document.querySelectorAll('*').length");
            var netTriggered = getReqCount() - beforeReq;
            var httpErrs = getErrCount() - beforeErr;
            var closedAfterValid = hasDialog && await page.Locator("[role='dialog']:visible, .modal:visible").CountAsync() == 0;
            var domUpdated = beforeValidSig != afterValidSig;

            var validReaction = httpErrs > 0
                ? $"Failed with {httpErrs} HTTP error(s)"
                : closedAfterValid
                    ? $"Submitted & closed (net={netTriggered})"
                    : domUpdated || netTriggered > 0
                        ? $"Responded (dom={domUpdated}, net={netTriggered})"
                        : "No observable reaction on submit";

            var status = httpErrs > 0 ? "Failed" : (closedAfterValid || domUpdated || netTriggered > 0) ? "Passed" : "Warning";
            formChecks.Add(new AppFlowFormCheckDto(
                page.Url, triggerText, fieldCount, emptyReaction, validReaction, httpErrs, status, sw.ElapsedMilliseconds));

            if (httpErrs > 0)
            {
                issues.Add(new AppFlowIssueDto(
                    "Form Submission API Error", "High", page.Url, $"{triggerText} Form",
                    $"Fill {fieldCount} field(s) and submit", "Form submits without 4xx/5xx errors", validReaction,
                    new[] { $"Open {page.Url}", $"Click '{triggerText}'", "Fill form fields and submit", "Observe HTTP >= 400 error." }));
            }
            else if (status == "Warning")
            {
                issues.Add(new AppFlowIssueDto(
                    "Unresponsive Form Submit", "Medium", page.Url, $"{triggerText} Form",
                    $"Fill {fieldCount} field(s) and submit", "Form closes, updates UI, or sends API request", validReaction,
                    new[] { $"Open {page.Url}", $"Click '{triggerText}'", "Fill fields and click Submit", "Observe no UI or network reaction." }));
            }
        }
        catch { /* best effort form probe */ }
    }

    private static async Task<string> CaptureKpiSnapshotAsync(IPage page)
    {
        try
        {
            var snap = await page.EvaluateAsync<string>(@"() => {
                const nums = [];
                for (const el of Array.from(document.querySelectorAll('h1,h2,h3,[class*=""stat"" i],[class*=""kpi"" i],[class*=""card"" i] strong,[class*=""card"" i] b'))) {
                    const t = (el.innerText || '').replace(/\s+/g, ' ').trim();
                    if (t && /\d/.test(t) && t.length <= 40) nums.push(t);
                }
                return nums.slice(0, 8).join(' | ');
            }");
            return snap ?? string.Empty;
        }
        catch { return string.Empty; }
    }

    private static async Task<bool> TestFinalLogoutAsync(IPage page, List<AppFlowClickCheckDto> clickChecks)
    {
        try
        {
            var signOutBtn = page.Locator("button:has-text('Sign out'):visible, button:has-text('Log out'):visible, button:has-text('Logout'):visible").First;
            if (await signOutBtn.CountAsync() == 0)
            {
                var profileTrigger = page.Locator("header button:visible, [class*='profile' i] button:visible").Last;
                if (await profileTrigger.CountAsync() > 0)
                {
                    await profileTrigger.ClickAsync(new LocatorClickOptions { Timeout = 2500 });
                    await page.WaitForTimeoutAsync(250);
                }
                signOutBtn = page.Locator("button:has-text('Sign out'):visible, button:has-text('Log out'):visible, button:has-text('Logout'):visible").First;
            }
            if (await signOutBtn.CountAsync() == 0) return false;

            var sw = Stopwatch.StartNew();
            var beforeUrl = page.Url;
            await signOutBtn.ClickAsync(new LocatorClickOptions { Timeout = 3000 });
            await page.WaitForTimeoutAsync(800);
            sw.Stop();

            var hasPwd = await page.Locator("input[type='password']:visible").CountAsync() > 0;
            var urlChanged = !string.Equals(beforeUrl, page.Url, StringComparison.OrdinalIgnoreCase);
            var ok = hasPwd || urlChanged || page.Url.Contains("login", StringComparison.OrdinalIgnoreCase);
            clickChecks.Add(new AppFlowClickCheckDto(
                beforeUrl, "button", "Sign out (Final Check)", "button:sign-out", "Click 'Sign out'",
                ok ? "Session cleared & returned to login" : "Sign out clicked (no login redirect detected)",
                ok ? "Passed" : "Warning", urlChanged, hasPwd, 1, 0, sw.ElapsedMilliseconds));
            return true;
        }
        catch { return false; }
    }

    private static async Task<bool> PerformPreLoginAsync(IPage page, PreLoginCredentials? preLogin, string targetUrl)
    {
        if (preLogin is null || string.IsNullOrWhiteSpace(preLogin.Username) || string.IsNullOrWhiteSpace(preLogin.Password))
            return false;
        try
        {
            var loginUrl = string.IsNullOrWhiteSpace(preLogin.LoginUrl) ? targetUrl : preLogin.LoginUrl.Trim();
            await page.GotoAsync(loginUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 25000 });
            await page.WaitForTimeoutAsync(1000);

            var pwdInput = page.Locator("input[type='password']:visible").First;
            if (await pwdInput.CountAsync() == 0) return false;

            var userInput = page.Locator("input[type='email']:visible, input[name*='user' i]:visible, input[name*='email' i]:visible, input[type='text']:visible").First;
            if (await userInput.CountAsync() > 0)
                await userInput.FillAsync(preLogin.Username.Trim());

            await pwdInput.FillAsync(preLogin.Password);

            var submitBtn = page.Locator("button[type='submit']:visible, input[type='submit']:visible").First;
            if (await submitBtn.CountAsync() == 0)
                submitBtn = page.Locator("button:not([role='tab']):has-text('Sign in'):visible, button:not([role='tab']):has-text('Log in'):visible, button:not([role='tab']):has-text('Login'):visible").First;

            if (await submitBtn.CountAsync() > 0)
                await submitBtn.ClickAsync();
            else
                await pwdInput.PressAsync("Enter");

            try
            {
                await pwdInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden, Timeout = 12000 });
                await page.WaitForTimeoutAsync(1000);
                return true;
            }
            catch
            {
                await page.WaitForTimeoutAsync(1500);
                return await page.Locator("input[type='password']:visible").CountAsync() == 0;
            }
        }
        catch { return false; }
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private sealed class NavButtonCandidate
    {
        public int Index { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    private sealed class NavCandidate
    {
        public int Index { get; set; }
        public string Text { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    private sealed class ClickCandidate
    {
        public int Index { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string Selector { get; set; } = string.Empty;
        public bool Disabled { get; set; }
        public bool IsActive { get; set; }
    }

    private sealed class ViewportDims
    {
        public int ScrollWidth { get; set; }
        public int InnerWidth { get; set; }
    }
}
