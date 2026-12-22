// Background Service Worker: manages recording state, offline buffer & recovery, screenshot capture, and API sync
interface RecordingState {
  state: 'idle' | 'recording' | 'paused';
  apiUrl: string;
  accessToken: string | null;
  organizationId: string | null;
  projectId: string | null;
  environmentId: string | null;
  sessionId: string | null;
  startedAtMs: number;
  stepCount: number;
  networkCount: number;
  errorCount: number;
  bufferedSteps: any[];
  bufferedNetwork: any[];
  bufferedConsole: any[];
  lastSteps?: string[];
  lastRequests?: string[];
  lastErrors?: string[];
}

const PROD_API_URL = 'https://ext-u03f.onrender.com/api/v1';

const DEFAULT_STATE: RecordingState = {
  state: 'idle',
  apiUrl: PROD_API_URL,
  accessToken: null,
  organizationId: null,
  projectId: null,
  environmentId: null,
  sessionId: null,
  startedAtMs: 0,
  stepCount: 0,
  networkCount: 0,
  errorCount: 0,
  bufferedSteps: [],
  bufferedNetwork: [],
  bufferedConsole: []
};

async function getState(): Promise<RecordingState> {
  const res = await chrome.storage.local.get('reproState');
  const merged: RecordingState = { ...DEFAULT_STATE, ...(res.reproState || {}) };
  if (!merged.apiUrl || merged.apiUrl.startsWith('http://localhost:5143')) {
    merged.apiUrl = PROD_API_URL;
    await saveState(merged);
  }
  return merged;
}

async function saveState(s: RecordingState) {
  await chrome.storage.local.set({ reproState: s });
}

async function apiFetch(s: RecordingState, path: string, method = 'GET', body?: unknown) {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' };
  if (s.accessToken) headers['Authorization'] = `Bearer ${s.accessToken}`;
  if (s.organizationId) headers['X-Organization-Id'] = s.organizationId;

  const resp = await fetch(`${s.apiUrl}${path}`, {
    method,
    headers,
    body: body ? JSON.stringify(body) : undefined
  });
  if (!resp.ok) throw new Error(`API ${resp.status}`);
  return resp.json();
}

async function flushBuffer(s: RecordingState) {
  if (!s.sessionId || !s.accessToken) return;
  if (s.bufferedSteps.length === 0 && s.bufferedNetwork.length === 0 && s.bufferedConsole.length === 0) return;

  const payload = {
    steps: s.bufferedSteps.splice(0),
    networkLogs: s.bufferedNetwork.splice(0),
    consoleLogs: s.bufferedConsole.splice(0)
  };
  await saveState(s);

  try {
    await apiFetch(s, `/sessions/${s.sessionId}/events`, 'POST', payload);
  } catch {
    // Re-queue on transient network failure so no events are silently discarded
    const latest = await getState();
    latest.bufferedSteps.unshift(...payload.steps);
    latest.bufferedNetwork.unshift(...payload.networkLogs);
    latest.bufferedConsole.unshift(...payload.consoleLogs);
    await saveState(latest);
  }
}

async function broadcastStateToTabs(s: RecordingState) {
  const tabs = await chrome.tabs.query({});
  for (const t of tabs) {
    if (t.id) {
      chrome.tabs.sendMessage(t.id, {
        type: 'REPRO_STATE_SYNC',
        state: s.state,
        stepCounter: s.stepCount,
        startTime: s.startedAtMs
      }).catch(() => {});
    }
  }
}

function dataUrlToBlob(dataUrl: string): Blob {
  const [header, base64] = dataUrl.split(',');
  const mime = header.match(/:(.*?);/)?.[1] || 'image/png';
  const bin = atob(base64);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  return new Blob([bytes], { type: mime });
}

async function captureAndUploadScreenshot(s: RecordingState, caption: string) {
  if (!s.sessionId || !s.accessToken) return;
  try {
    const [tab] = await chrome.tabs.query({ active: true, lastFocusedWindow: true });
    const dataUrl = tab?.windowId
      ? await chrome.tabs.captureVisibleTab(tab.windowId, { format: 'png' })
      : await chrome.tabs.captureVisibleTab({ format: 'png' });
    const blob = dataUrlToBlob(dataUrl);
    const form = new FormData();
    form.append('file', blob, `screenshot-${Date.now()}.png`);
    form.append('caption', caption);
    await fetch(`${s.apiUrl}/sessions/${s.sessionId}/screenshots`, {
      method: 'POST',
      headers: {
        'Authorization': `Bearer ${s.accessToken}`,
        ...(s.organizationId ? { 'X-Organization-Id': s.organizationId } : {})
      },
      body: form
    });
  } catch { /* ignore if active tab is restricted */ }
}

let lastAutoShotAtMs = 0;

async function maybeCaptureErrorScreenshot(s: RecordingState, caption: string) {
  if (s.state !== 'recording' || !s.sessionId || !s.accessToken) return;
  const now = Date.now();
  if (now - lastAutoShotAtMs < 2500) return;
  lastAutoShotAtMs = now;
  await captureAndUploadScreenshot(s, caption);
}

chrome.runtime.onMessage.addListener((msg, _sender, sendResponse) => {
  (async () => {
    try {
      const s = await getState();

    if (msg.type === 'REPRO_GET_STATE') {
      sendResponse(s);
      return;
    }

    if (msg.type === 'REPRO_SET_AUTH') {
      s.apiUrl = msg.apiUrl || s.apiUrl;
      s.accessToken = msg.accessToken;
      if (msg.refreshToken) (s as any).refreshToken = msg.refreshToken;
      if (msg.userRole !== undefined) (s as any).userRole = msg.userRole;
      if (msg.userName !== undefined) (s as any).userName = msg.userName;
      if (msg.userEmail !== undefined) (s as any).userEmail = msg.userEmail;
      if (msg.orgName !== undefined) (s as any).orgName = msg.orgName;
      s.organizationId = msg.organizationId;
      s.projectId = msg.projectId;
      s.environmentId = msg.environmentId;
      await saveState(s);
      sendResponse({ ok: true });
      return;
    }

    if (msg.type === 'REPRO_START') {
      const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
      const projectId = msg.projectId || s.projectId;
      const environmentId = (msg.environmentId || s.environmentId) || null;
      if (!projectId) throw new Error('Project is required. Please sign out and sign in again.');
      const created = await apiFetch(s, '/sessions', 'POST', {
        projectId,
        environmentId,
        title: msg.title || tab?.title || 'Recorded QA Session',
        applicationUrl: tab?.url || 'about:blank',
        browserName: navigator.userAgent.includes('Edg/') ? 'Edge' : 'Chrome',
        browserVersion: 'MV3',
        operatingSystem: navigator.platform || 'Windows',
        viewportWidth: tab?.width || 1280,
        viewportHeight: tab?.height || 800
      });

      s.state = 'recording';
      s.sessionId = created.data.id;
      s.startedAtMs = Date.now();
      s.stepCount = 1;
      s.networkCount = 0;
      s.errorCount = 0;
      s.bufferedSteps = [{
        stepOrder: 1,
        actionType: 1,
        description: `Open ${tab?.url || 'page'}`,
        pageUrl: tab?.url,
        recordedAt: new Date().toISOString(),
        elapsedMs: 0
      }];
      s.bufferedNetwork = [];
      s.bufferedConsole = [];
      s.lastSteps = [`1. Open ${tab?.url || 'page'}`];
      s.lastRequests = [];
      s.lastErrors = [];
      await saveState(s);
      if (tab?.id) {
        await chrome.scripting.executeScript({ target: { tabId: tab.id }, files: ['content.js'] }).catch(() => {});
      }
      await broadcastStateToTabs(s);
      sendResponse({ ok: true, sessionId: s.sessionId });
      return;
    }

    if (msg.type === 'REPRO_PAUSE') {
      s.state = 'paused';
      await saveState(s);
      await broadcastStateToTabs(s);
      sendResponse({ ok: true });
      return;
    }

    if (msg.type === 'REPRO_RESUME') {
      s.state = 'recording';
      await saveState(s);
      await broadcastStateToTabs(s);
      sendResponse({ ok: true });
      return;
    }

    if (msg.type === 'REPRO_STOP') {
      s.state = 'idle';
      await saveState(s);
      await broadcastStateToTabs(s);
      await captureAndUploadScreenshot(s, 'Session end state');
      await flushBuffer(s);
      if (s.sessionId) {
        await apiFetch(s, `/sessions/${s.sessionId}/complete`, 'POST', {});
      }
      sendResponse({ ok: true, sessionId: s.sessionId });
      return;
    }

    if (msg.type === 'REPRO_GENERATE_BUG') {
      await flushBuffer(s);
      const bug = await apiFetch(s, `/sessions/${s.sessionId}/generate-bug`, 'POST', msg.payload || {});
      sendResponse({ ok: true, bug: bug.data });
      return;
    }

    if (msg.type === 'REPRO_ADD_MANUAL_STEP') {
      if (s.state === 'recording' || s.state === 'paused') {
        s.stepCount++;
        s.bufferedSteps.push({
          stepOrder: s.stepCount,
          actionType: 10, // ManualNote
          description: msg.description || 'Manual tester note',
          recordedAt: new Date().toISOString(),
          elapsedMs: Date.now() - s.startedAtMs
        });
        s.lastSteps = [...(s.lastSteps || []), `${s.stepCount}. ${msg.description || 'Manual tester note'}`].slice(-40);
        await saveState(s);
      }
      sendResponse({ ok: true, stepCount: s.stepCount });
      return;
    }

    if (msg.type === 'REPRO_FILL_FORM') {
      const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
      if (!tab?.id) {
        sendResponse({ ok: false, filled: 0 });
        return;
      }
      const results = await chrome.scripting.executeScript({
        target: { tabId: tab.id, allFrames: true },
        func: async (mode: 'realistic' | 'tricky') => {
          const rand = <T>(arr: T[]): T => arr[Math.floor(Math.random() * arr.length)];
          const realisticNames = ['Aarav Mehta', 'Sneha Kulkarni', 'Rohan Patil', 'Priya Nair', 'Vikram Rao', 'Ananya Sharma'];
          const realisticApps = ['Acme HR Portal', 'FinPulse Suite', 'Nova Commerce', 'Clove Task Hub', 'Vertex CRM'];
          const realisticStacks = [
            'Angular 19, ASP.NET Core 8, PostgreSQL',
            'React 19, Node.js, Supabase',
            'Next.js, TypeScript, PostgreSQL',
            'Vue 3, .NET 8, Redis'
          ];
          const realisticTasks = [
            'Verify API error handling on submit',
            'Audit role permissions and tenant isolation',
            'Update dashboard analytics filters',
            'Fix form validation on edge-case inputs',
            'Optimize session replay timeline loading'
          ];
          const realisticPurposes = [
            'Streamline team workflows with real-time tracking and automated reporting.',
            'Centralize QA bug capture, replay diagnostics, and release readiness.',
            'Provide multi-tenant analytics and role-based collaboration across teams.'
          ];
          const realisticFeatures = [
            'Role-based access, real-time SignalR alerts, interactive charts, CSV export.',
            'Automated session recording, Playwright replay, edge-case form testing.',
            'Multi-organization isolation, audit trail, custom workflow statuses.'
          ];
          const realisticDetails = [
            'Built with modular architecture, responsive dark-first UI, and REST APIs.',
            'Supports multi-environment staging/QA deployments with automated health checks.',
            'Includes end-to-end validation, structured logging, and secure token auth.'
          ];
          const realisticNotes = [
            'Ensure WCAG AA contrast, responsive mobile layout, and strict input validation.',
            'Verify all error states return clear user-facing messages and HTTP status codes.',
            'Include automated unit and integration tests for critical user flows.'
          ];
          const realisticDepts = ['Engineering', 'QA Automation', 'Product Ops', 'Platform'];
          const realisticLocs = ['Hyderabad', 'Bengaluru', 'Mumbai', 'Pune'];
          const trickyTextPool = [
            "Sinéad O'Brien",
            '<script>/*probe*/</script>',
            '<b>Bold</b> &amp; markup test',
            'Zoë Müller 🚀 日本語',
            `Long boundary test: ${'A'.repeat(300)}`,
            '   leading & trailing spaces   ',
            "D'Angelo & Sons \"Quoted\" \\ Slash",
            "Line1\nLine2\tTabbed\r\nLine3",
            'RTL-test \u202Etxet-desrever\u202C',
            'ZeroWidth\u200BJoiner\u200DTest',
            '{"key": "value", "nested": [1, 2, true]}',
            '../../../etc/hosts?probe=1&x=2#hash',
            'NULL; undefined; NaN; Infinity',
            'Emoji cluster 👨‍👩‍👧‍👦🏳️‍🌈🔥💯⚡',
            'Greek & Cyrillic: Ω≈ç√∫˜µ≤≥÷ Привет',
            '~!@#$%^&*()_+-={}[]|:;"\'<>,.?/',
            'Curly “quotes” and ‘apostrophes’ — em-dash',
            '   '
          ];

          const usedValues = new Set<string>();
          const pickUnique = (arr: string[], idx: number): string => {
            const unused = arr.filter(x => !usedValues.has(x));
            const chosen = unused.length > 0 ? unused[Math.floor(Math.random() * unused.length)] : arr[idx % arr.length];
            usedValues.add(chosen);
            return chosen;
          };

          const getLabelHint = (el: HTMLElement): string => {
            const parts: string[] = [
              el.getAttribute('name') || '',
              el.id || '',
              el.getAttribute('placeholder') || '',
              el.getAttribute('aria-label') || '',
              el.getAttribute('inputmode') || '',
              el.getAttribute('autocomplete') || '',
              (el as HTMLInputElement).type || ''
            ];
            if (el.id) {
              const lbl = document.querySelector(`label[for="${CSS.escape(el.id)}"]`);
              if (lbl?.textContent) parts.push(lbl.textContent);
            }
            const wrappingLabel = el.closest('label');
            if (wrappingLabel?.textContent && wrappingLabel.textContent.length < 80) parts.push(wrappingLabel.textContent);
            // Walk up at most 2 field wrappers only while there is a single form control in that wrapper (never bleed across sibling columns!)
            let cur: HTMLElement | null = el.parentElement;
            for (let depth = 0; depth < 2 && cur; depth++) {
              const controls = cur.querySelectorAll('input, textarea, select').length;
              if (controls > 1) break;
              const lbl = cur.querySelector('label');
              if (lbl?.textContent && lbl.textContent.length < 80) parts.push(lbl.textContent);
              const prefixTxt = Array.from(cur.querySelectorAll('span, div'))
                .map(n => (n.textContent || '').trim())
                .find(t => t === '₹' || t === '$' || t === '€' || t === '£' || t === 'INR' || t === 'USD' || t === '%');
              if (prefixTxt) parts.push(`currency_${prefixTxt}`);
              cur = cur.parentElement;
            }
            return parts.join(' ').toLowerCase();
          };

          const visibleModals = Array.from(document.querySelectorAll<HTMLElement>('[role="dialog"], [aria-modal="true"], dialog[open], .modal'))
            .filter(m => {
              const r = m.getBoundingClientRect();
              const style = window.getComputedStyle(m);
              return r.width > 120 && r.height > 120 && style.display !== 'none' && style.visibility !== 'hidden';
            });
          const scopeRoot: ParentNode = visibleModals.length > 0 ? visibleModals[visibleModals.length - 1] : document;

          let count = 0;

          // Select custom category/option tile buttons FIRST so Description/Notes can match the selected category
          let selectedCategoryText = '';
          const skipBtnRe = /^(cancel|close|save|submit|create|add|update|delete|remove|manage|edit|reset|clear|ok|done|back|next|×|✕|\+|sign in|log in|logout)$/i;
          const pickerGroups = Array.from(scopeRoot.querySelectorAll<HTMLElement>('label, h3, h4, p, div, span'))
            .filter(el => {
              const t = (el.textContent || '').trim();
              return t.length < 40 && /\b(category|payment|method|account|transaction type|priority)\b/i.test(t) && !el.closest('button');
            });
          for (const lbl of pickerGroups) {
            const container = lbl.parentElement?.parentElement || lbl.parentElement;
            if (!container) continue;
            const buttons = Array.from(container.querySelectorAll<HTMLButtonElement>('button'))
              .filter(b => {
                if (b.disabled) return false;
                const txt = (b.textContent || '').trim();
                if (!txt || txt.length > 40 || skipBtnRe.test(txt)) return false;
                if (b.getAttribute('type') === 'submit') return false;
                const r = b.getBoundingClientRect();
                return r.width > 0 && r.height > 0;
              });
            if (buttons.length >= 2) {
              const nextIdx = (((window as any).__reproCatIdx ?? -1) + 1) % buttons.length;
              (window as any).__reproCatIdx = nextIdx;
              const chosen = buttons[nextIdx];
              chosen.click();
              if (!selectedCategoryText) selectedCategoryText = (chosen.textContent || '').trim();
              count++;
            }
          }

          // Detect form domain from active modal/page text so Description & Notes stay relevant
          const contextText = `${(scopeRoot as HTMLElement).textContent || ''} ${document.title} ${location.href}`.toLowerCase();
          const isFinanceForm = /\b(transaction|expense|income|budget|savings|amount|salary|emi|grocer|invoice|payment|inr|usd|rupee)\b/.test(contextText);
          const isHrForm = /\b(employee|candidate|hr|onboarding|leave|attendance|payroll|department)\b/.test(contextText);
          const isOrderForm = /\b(order|checkout|cart|shipping|delivery|booking|product|quantity)\b/.test(contextText);
          const isTaskForm = /\b(task|ticket|bug|issue|sprint|milestone|project|story|epic)\b/.test(contextText);

          const categoryDescriptions: Record<string, string> = {
            'education': 'Semester tuition fee payment',
            'emi': 'Monthly loan EMI installment',
            'loan': 'Monthly loan EMI installment',
            'electricity': 'Monthly electricity bill payment',
            'entertainment': 'Movie tickets and weekend outing',
            'family': 'Monthly household family expense',
            'food': 'Lunch and dining expense',
            'dining': 'Lunch and dining expense',
            'grocer': 'Weekly supermarket groceries',
            'health': 'Pharmacy and medical consultation',
            'medical': 'Pharmacy and medical consultation',
            'insurance': 'Insurance policy renewal payment',
            'travel': 'Commute and travel booking',
            'shopping': 'Personal essentials purchase',
            'rent': 'Monthly house rent payment',
            'salary': 'Monthly salary credit'
          };
          const pickFinanceDescription = (idx: number): string => {
            const catLow = selectedCategoryText.toLowerCase();
            for (const [key, desc] of Object.entries(categoryDescriptions)) {
              if (catLow.includes(key)) return desc;
            }
            if (selectedCategoryText) return `${selectedCategoryText} transaction entry`;
            return pickUnique(['Monthly utility bill payment', 'Weekly supermarket groceries', 'Lunch and dining expense', 'Semester tuition fee payment'], idx);
          };
          const contextNotesPool = isFinanceForm
            ? [
                selectedCategoryText ? `Paid for ${selectedCategoryText.toLowerCase()} via UPI; receipt saved.` : 'Paid via UPI; receipt saved for monthly tracking.',
                'Verified against bank statement and monthly budget.',
                'Auto-tracked expense entry for personal records.'
              ]
            : isHrForm
            ? ['Onboarding documentation verified and attached.', 'Employee details reviewed by HR coordinator.']
            : isOrderForm
            ? ['Standard delivery requested; invoice saved.', 'Order verified with billing address details.']
            : isTaskForm
            ? realisticNotes
            : ['Sample test entry added for form validation.', 'Verified required fields and saved record.'];
          const contextDetailsPool = isFinanceForm
            ? [pickFinanceDescription(0), pickFinanceDescription(1)]
            : isHrForm
            ? ['Updated employee profile and role details', 'New team member onboarding record']
            : isOrderForm
            ? ['Customer order for standard items', 'Express delivery order request']
            : isTaskForm
            ? realisticDetails
            : ['Sample record description', 'General test entry details'];

          const inputs = Array.from(scopeRoot.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input, textarea'))
            .filter(el => {
              if (el.disabled || el.readOnly) return false;
              if (el.closest('header, nav, [data-repro-ignore]')) return false;
              if (['hidden', 'submit', 'button', 'checkbox', 'radio', 'file', 'search'].includes(el.type)) return false;
              const rect = el.getBoundingClientRect();
              return rect.width > 0 && rect.height > 0;
            });

          const todayIso = new Date().toISOString().slice(0, 10);
          const classifyField = (el: HTMLInputElement | HTMLTextAreaElement, hint: string): string => {
            const type = (el.getAttribute('type') || el.type || 'text').toLowerCase();
            const inputMode = (el.getAttribute('inputmode') || '').toLowerCase();
            const hasCurrencyPrefix = hint.includes('currency_₹') || hint.includes('currency_$') || hint.includes('currency_€') || hint.includes('currency_£') || hint.includes('currency_inr') || hint.includes('currency_usd');
            const isNumericType = type === 'number' || inputMode === 'decimal' || inputMode === 'numeric';

            // 1. Explicit native input types always win first
            if (type === 'password' || /\b(password|passcode|pwd)\b/.test(hint)) return 'password';
            if (type === 'email' || /\b(email|e-mail)\b/.test(hint)) return 'email';
            if (type === 'date' || /\bdd\s*[-/]\s*mm\s*[-/]\s*yyyy\b/.test(hint)) return 'date';
            if (type === 'datetime-local') return 'datetime-local';
            if (type === 'time') return 'time';
            if (type === 'month') return 'month';
            if (type === 'url' || /\b(website|url|link|attachment)\b/.test(hint)) return 'url';
            if (type === 'tel' || /\b(phone|mobile|whatsapp|contact\s*number)\b/.test(hint)) return 'phone';
            if (isNumericType) {
              if (/\b(last\s*4|last\s*four|last4|card\s*digits)\b/.test(hint)) return 'last4';
              if (/\b(pin|pincode|zip|postal|otp|cvv|cvc)\b/.test(hint)) return 'numericCode';
              if (/\b(minimum\s*balance|min\s*balance)\b/.test(hint)) return 'minBalance';
              if (/\b(opening\s*balance|initial\s*balance)\b/.test(hint)) return 'openingBalance';
              if (/\b(percent|percentage|progress|interest|apr|currency_%)\b/.test(hint)) return 'percentage';
              return 'number';
            }

            // 2. Explicit text-intent keywords ALWAYS beat domain nouns like "budget", "salary", "account"
            if (el instanceof HTMLTextAreaElement || /\b(note|notes|remark|remarks|comment|comments|memo|feedback|requirement|requirements)\b/.test(hint)) return 'notes';
            if (/\b(description|summary|details|detail|bio|about)\b/.test(hint)) return 'description';
            if (/\b(purpose|goal|objective|reason)\b/.test(hint)) return 'purpose';
            if (/\b(title|subject|headline|task\s*name)\b/.test(hint)) return 'title';
            if (/\b(account\s*name|wallet\s*name|account\s*title|nickname)\b/.test(hint)) return 'accountName';
            if (/\b(institution|bank|lender|provider|issuer|branch)\b/.test(hint)) return 'institution';
            if (/\b(ifsc|routing|swift|iban)\b/.test(hint)) return 'ifsc';
            if (/\b(stack|tech|framework)\b/.test(hint)) return 'stack';
            if (/\b(feature|features|capability|capabilities)\b/.test(hint)) return 'features';
            if (/\b(department|team)\b/.test(hint)) return 'department';
            if (/\b(location|city|address)\b/.test(hint)) return 'location';
            if (/\b(project\s*name|application\s*name|app\s*name)\b/.test(hint)) return 'projectName';
            if (/\b(last\s*4|last\s*four|last4|card\s*digits)\b/.test(hint)) return 'last4';
            if (/\b(pin|pincode|zip|postal|otp|cvv|cvc)\b/.test(hint)) return 'numericCode';
            if (/\b(percent|percentage|progress|interest|apr|currency_%)\b/.test(hint)) return 'percentage';
            if (/\b(full\s*name|first\s*name|last\s*name|your\s*name|contact\s*name|customer|employee|candidate|author|owner|username)\b/.test(hint)) return 'personName';

            // 3. Currency / numeric label keywords (only when NOT already matched as description/notes/name/etc.)
            if (/\b(minimum\s*balance|min\s*balance)\b/.test(hint)) return 'minBalance';
            if (/\b(opening\s*balance|initial\s*balance)\b/.test(hint)) return 'openingBalance';
            if (hasCurrencyPrefix || /\b(balance|amount|price|cost|fee|limit|deposit|target|total|allocation|contribution|emi|budget|salary|income|qty|quantity)\b/.test(hint)) return 'number';
            if (/\b(key|code)\b/.test(hint)) return 'code';
            if (/\bname\b/.test(hint)) return 'personName';

            return 'genericText';
          };

          const isBudgetForm = /\b(set\s*budget|edit\s*budget|monthly\s*budget|budget\s*limit|category\s*allocations)\b/.test(contextText);
          const budgetDescriptions = [
            'Monthly essentials & savings',
            'Bills, groceries & travel budget',
            'Year-end family & holiday plan',
            'Fixed utilities & rent cap',
            'Lean savings-focused budget',
            'Household & healthcare buffer',
            'Weekend & dining spending cap',
            'Balanced monthly allocation'
          ];
          const fillTurn = ((window as any).__reproFillTurn = ((window as any).__reproFillTurn || 0) + 1);

          const realisticPassword = `ReproTest#${Math.floor(1000 + Math.random() * 8999)}!`;
          const trickyPasswordPool = ['123', '   ', "P@ss'word\"<>1", 'a'.repeat(128), 'password'];
          const trickyOffset = ((window as any).__reproTrickyOffset = ((window as any).__reproTrickyOffset || 0) + 1);
          for (let i = 0; i < inputs.length; i++) {
            const el = inputs[i];
            const hint = getLabelHint(el);
            const kind = classifyField(el, hint);
            const person = pickUnique(realisticNames, i);
            const maxLenAttr = el.maxLength > 0 ? el.maxLength : 0;
            let val = '';

            if (mode === 'realistic') {
              switch (kind) {
                case 'password': val = realisticPassword; break;
                case 'date': val = todayIso; break;
                case 'datetime-local': val = `${todayIso}T10:30`; break;
                case 'time': val = '10:30'; break;
                case 'month': val = todayIso.slice(0, 7); break;
                case 'email': val = `${person.split(' ')[0].toLowerCase()}.${i + 1}@acme.example`; break;
                case 'phone': val = `98${Math.floor(10000000 + Math.random() * 89999999)}`; break;
                case 'url': val = 'https://staging.example.com/evidence'; break;
                case 'last4': val = String(Math.floor(1000 + Math.random() * 8999)); break;
                case 'numericCode': {
                  const len = maxLenAttr > 0 && maxLenAttr <= 8 ? maxLenAttr : (/\b(zip|pin|postal)\b/.test(hint) ? 6 : 4);
                  val = Array.from({ length: len }, () => Math.floor(Math.random() * 10)).join('');
                  break;
                }
                case 'ifsc': val = rand(['HDFC0001234', 'ICIC0000456', 'SBIN0007890']); break;
                case 'institution': val = rand(['HDFC Bank', 'ICICI Bank', 'State Bank of India', 'Axis Bank', 'Kotak Mahindra Bank']); break;
                case 'accountName': val = rand(['Primary Savings Account', 'Salary Account', 'Daily Expenses Wallet', 'Emergency Reserve']); break;
                case 'minBalance': val = String(rand(['1000', '2500', '5000', '10000'])); break;
                case 'openingBalance': val = String(rand(['15000', '25000', '50000', '75000'])); break;
                case 'percentage': val = String(Math.floor(15 + Math.random() * 75)); break;
                case 'number': {
                  const max = el.max ? Number(el.max) : (isBudgetForm ? 50000 : 10000);
                  const min = el.min ? Number(el.min) : 100;
                  const base = isBudgetForm ? Math.floor(2000 + Math.random() * 18000) : Math.floor(500 + Math.random() * 4500);
                  val = String(Math.min(max, Math.max(min, base)));
                  break;
                }
                case 'notes': val = pickUnique(contextNotesPool, i); break;
                case 'description': val = isBudgetForm ? budgetDescriptions[(fillTurn + i) % budgetDescriptions.length] : (isFinanceForm ? pickFinanceDescription(i) : pickUnique(contextDetailsPool, i)); break;
                case 'purpose': val = pickUnique(realisticPurposes, i); break;
                case 'title': val = isBudgetForm ? 'Monthly Budget Plan' : (isFinanceForm ? pickFinanceDescription(i) : pickUnique(realisticTasks, i)); break;
                case 'stack': val = pickUnique(realisticStacks, i); break;
                case 'features': val = pickUnique(realisticFeatures, i); break;
                case 'department': val = pickUnique(realisticDepts, i); break;
                case 'location': val = pickUnique(realisticLocs, i); break;
                case 'projectName': val = pickUnique(realisticApps, i); break;
                case 'code': val = rand(['ACME', 'FIN', 'QA', 'OPS', 'CRM']); break;
                case 'personName': val = person; break;
                default: val = isBudgetForm ? pickUnique(budgetDescriptions, i) : (isFinanceForm ? pickFinanceDescription(i) : person); break;
              }
              if (maxLenAttr > 0 && val.length > maxLenAttr) val = val.slice(0, maxLenAttr);
            } else {
              switch (kind) {
                case 'password': val = rand(trickyPasswordPool); break;
                case 'date': val = rand(['1800-01-01', '9999-12-31', '2099-02-28']); break;
                case 'datetime-local': val = rand(['1800-01-01T00:00', '9999-12-31T23:59']); break;
                case 'email': val = rand(['invalid-email@@example', 'missing-domain@', 'spaces in@email.com', "o'brien@bad..com"]); break;
                case 'phone': val = rand(['-999abc', '00000', '+91-INVALID', '123']); break;
                case 'last4':
                case 'numericCode': val = rand(['abcd', '12', '123456789', '-123']); break;
                case 'percentage': val = rand(['150', '-25', '999']); break;
                case 'minBalance':
                case 'openingBalance':
                case 'number': val = rand(['-999', '0', '999999999', 'abc']); break;
                default: val = pickUnique(trickyTextPool, i + trickyOffset); break;
              }
            }
            const proto = el instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
            const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
            if (setter) setter.call(el, val);
            else el.value = val;
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
            count++;
          }

          // Multi-pass cascading <select> filler (handles Project -> Scope -> Milestone AND From/To distinct accounts)
          const usedByOptionSet = new Map<string, Set<string>>();
          const fillSelects = (onlyUnset: boolean): number => {
            let filled = 0;
            const selects = Array.from(scopeRoot.querySelectorAll<HTMLSelectElement>('select'))
              .filter(s => !s.disabled && !s.closest('header, nav, [data-repro-ignore]') && s.getBoundingClientRect().width > 0 && s.getBoundingClientRect().height > 0);
            for (const sel of selects) {
              const curText = sel.options[sel.selectedIndex]?.text.trim() || '';
              const isUnset = sel.value === '' || /^select\b|^none$|^choose\b|^no other/i.test(curText);
              if (onlyUnset && !isUnset) continue;

              const validOpts = Array.from(sel.options).filter(
                o => !o.disabled && o.value !== '' && !/^select\b|^none$|^choose\b|^no other/i.test(o.text.trim())
              );
              if (validOpts.length === 0) continue;

              // Track option sets so paired dropdowns (From/To Account, Source/Destination) pick distinct values
              const sig = validOpts.map(o => o.value).sort().join('|');
              if (!usedByOptionSet.has(sig)) usedByOptionSet.set(sig, new Set<string>());
              const usedSet = usedByOptionSet.get(sig)!;

              const distinctFromSiblings = validOpts.filter(o => !usedSet.has(o.value));
              const otherOpts = distinctFromSiblings.filter(o => o.value !== sel.value);
              const pool = otherOpts.length > 0 ? otherOpts : (distinctFromSiblings.length > 0 ? distinctFromSiblings : validOpts);
              const chosen = pool[Math.floor(Math.random() * pool.length)];

              const selSetter = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')?.set;
              if (selSetter) selSetter.call(sel, chosen.value);
              else sel.value = chosen.value;
              sel.dispatchEvent(new Event('input', { bubbles: true }));
              sel.dispatchEvent(new Event('change', { bubbles: true }));
              usedSet.add(chosen.value);
              filled++;
            }
            return filled;
          };

          count += fillSelects(false);
          await new Promise(r => setTimeout(r, 450));
          count += fillSelects(true);
          await new Promise(r => setTimeout(r, 350));
          count += fillSelects(true);

          // Wait briefly for React/HTML5 inline validation messages to render, then report any visible error
          await new Promise(r => setTimeout(r, 350));
          let errorText = '';
          const errCandidates = Array.from(scopeRoot.querySelectorAll<HTMLElement>(
            '[role="alert"], .error, .invalid-feedback, .text-red-500, .text-red-600, .text-rose-500, .text-rose-600, .text-destructive, [aria-invalid="true"]'
          ));
          for (const el of errCandidates) {
            const rect = el.getBoundingClientRect();
            if (rect.width === 0 || rect.height === 0) continue;
            if (el.closest('label') && el.getAttribute('aria-invalid') !== 'true') continue;
            const txt = el.getAttribute('aria-invalid') === 'true'
              ? ((el as HTMLInputElement).validationMessage || el.getAttribute('placeholder') || el.getAttribute('name') || 'Invalid field')
              : (el.textContent || '').trim();
            if (!txt || txt === '*' || txt.length < 4) continue;
            errorText = txt.replace(/\s+/g, ' ').slice(0, 120);
            break;
          }
          if (!errorText) {
            const invalidInput = Array.from(scopeRoot.querySelectorAll<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>('input:invalid, textarea:invalid, select:invalid'))
              .find(el => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; });
            if (invalidInput) {
              errorText = (invalidInput.validationMessage || invalidInput.name || invalidInput.id || 'Invalid input').slice(0, 120);
            }
          }

          return { count, errorText };
        },
        args: [msg.mode]
      });
      const totalFilled = results.reduce((sum, r) => sum + (Number((r.result as any)?.count) || 0), 0);
      const detectedError = results.map(r => String((r.result as any)?.errorText || '')).find(t => t.length > 0) || '';
      if (detectedError && s.state === 'recording') {
        await maybeCaptureErrorScreenshot(s, `Validation error after ${msg.mode} fill: ${detectedError}`);
      }
      sendResponse({ ok: true, filled: totalFilled, errorDetected: detectedError || null });
      return;
    }

    if (msg.type === 'REPRO_SIGN_OUT') {
      s.state = 'idle';
      s.apiUrl = PROD_API_URL;
      s.accessToken = null;
      s.sessionId = null;
      delete (s as any).userName;
      delete (s as any).userEmail;
      delete (s as any).orgName;
      await saveState(s);
      sendResponse({ ok: true });
      return;
    }

    if (msg.type === 'REPRO_CAPTURE_SCREENSHOT') {
      await captureAndUploadScreenshot(s, msg.caption || 'Manual screenshot');
      sendResponse({ ok: true });
      return;
    }

    if (msg.type === 'REPRO_EVENT' && s.state === 'recording') {
      if (msg.kind === 'step') {
        s.stepCount++;
        s.bufferedSteps.push(msg.payload);
        s.lastSteps = [...(s.lastSteps || []), `${msg.payload.stepOrder}. ${msg.payload.description}`].slice(-40);
      } else if (msg.kind === 'network') {
        s.networkCount++;
        const netLine = `${msg.payload.method} ${msg.payload.url} -> ${msg.payload.statusCode || 'ERR'}`;
        s.lastRequests = [...(s.lastRequests || []), netLine].slice(-50);
        if (msg.payload.isFailure) {
          s.errorCount++;
          s.lastErrors = [...(s.lastErrors || []), netLine].slice(-20);
          void maybeCaptureErrorScreenshot(s, `API error: ${netLine.slice(0, 90)}`);
        }
        s.bufferedNetwork.push(msg.payload);
      } else if (msg.kind === 'console') {
        if (msg.payload.level !== 'warn') {
          s.errorCount++;
          const msgTxt = String(msg.payload.message || '');
          s.lastErrors = [...(s.lastErrors || []), `[console] ${msgTxt}`].slice(-20);
          void maybeCaptureErrorScreenshot(s, `Console error: ${msgTxt.slice(0, 80)}`);
        }
        s.bufferedConsole.push(msg.payload);
      }
      await saveState(s);
      if (s.bufferedSteps.length + s.bufferedNetwork.length + s.bufferedConsole.length >= 10) {
        await flushBuffer(s);
      }
      sendResponse({ ok: true });
      return;
    }
    } catch (err: any) {
      sendResponse({ ok: false, error: err?.message || String(err) });
    }
  })();
  return true; // keep message channel open for async response
});
