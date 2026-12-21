using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/artifacts")]
[Authorize]
public class ArtifactsController : ControllerBase
{
    private readonly ITenantAuthorizationService _tenantAuth;

    public ArtifactsController(ITenantAuthorizationService tenantAuth)
    {
        _tenantAuth = tenantAuth;
    }

    [HttpGet("local/{*encodedPath}")]
    public async Task<IActionResult> GetLocalArtifact(string encodedPath, CancellationToken ct)
    {
        var path = Uri.UnescapeDataString(encodedPath).Replace('\\', '/');
        if (path.Contains("..")) throw new ForbiddenException("Invalid artifact path.");

        // Enforce tenant isolation from path prefix "org-{guid}/..."
        var firstSegment = path.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (firstSegment is null || !firstSegment.StartsWith("org-") || !Guid.TryParse(firstSegment[4..], out var orgId))
            throw new ForbiddenException("Invalid artifact tenant scope.");

        await _tenantAuth.EnsureOrganizationAccessAsync(orgId, null, ct);

        var localRoot = Path.Combine(AppContext.BaseDirectory, "local_artifacts");
        var fullPath = Path.GetFullPath(Path.Combine(localRoot, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(Path.GetFullPath(localRoot), StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
            return NotFound();

        var contentType = fullPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png"
            : fullPath.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ? "image/webp"
            : "image/jpeg";

        return PhysicalFile(fullPath, contentType);
    }
}
