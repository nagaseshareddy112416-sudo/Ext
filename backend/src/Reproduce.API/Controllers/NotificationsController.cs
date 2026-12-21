using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> GetMine([FromQuery] bool unreadOnly = false, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId!.Value;
        var query = _db.Notifications.AsNoTracking().Where(n => n.RecipientUserId == userId);
        if (unreadOnly) query = query.Where(n => !n.IsRead);

        var items = await query.OrderByDescending(n => n.CreatedAt).Take(50)
            .Select(n => new { n.Id, n.Type, n.Title, n.Message, n.EntityType, n.EntityId, n.ActionUrl, n.IsRead, n.CreatedAt })
            .ToListAsync(ct);

        var unreadCount = await _db.Notifications.CountAsync(n => n.RecipientUserId == userId && !n.IsRead, ct);
        return Ok(ApiResponse<object>.Ok(new { unreadCount, items }));
    }

    [HttpPut("{id:guid}/read")]
    public async Task<ActionResult<ApiResponse<object>>> MarkRead(Guid id, CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.RecipientUserId == userId, ct)
                ?? throw new NotFoundException("Notification not found.");
        n.IsRead = true;
        n.ReadAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { marked = true }));
    }

    [HttpPut("read-all")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAllRead(CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var unread = await _db.Notifications.Where(x => x.RecipientUserId == userId && !x.IsRead).ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var n in unread) { n.IsRead = true; n.ReadAt = now; }
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { markedCount = unread.Count }));
    }
}
