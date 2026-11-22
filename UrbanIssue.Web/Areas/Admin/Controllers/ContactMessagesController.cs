using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.ViewModels.Admin;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>
/// Messages sent through the public contact form (PROJECT_PLAN 7.3). Newest first, 20 per page; opening a message marks it read.
/// The form itself (which creates the rows) belongs to task M4.
/// </summary>
public class ContactMessagesController(AppDbContext db) : AdminBaseController
{
    private const int PreviewLength = 140;

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var rows = db.ContactMessages.AsNoTracking()
            .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .Select(m => new ContactMessageRow(
                m.Id, m.Subject, m.Body.Length > PreviewLength ? m.Body.Substring(0, PreviewLength) + "…" : m.Body,
                m.Name, m.Email, m.IsRead, m.CreatedAt));

        return View(new ContactMessageListViewModel
        {
            Messages = await PagedList<ContactMessageRow>.CreateAsync(rows, page, ct),
            UnreadCount = await db.ContactMessages.CountAsync(m => !m.IsRead, ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id, CancellationToken ct = default)
    {
        var message = await db.ContactMessages.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (message is null) return NotFound();

        if (!message.IsRead)
        {
            message.IsRead = true;
            await db.SaveChangesAsync(ct);
        }

        return View(new ContactMessageDetailsViewModel
        {
            Id = message.Id,
            Subject = message.Subject,
            Name = message.Name,
            Email = message.Email,
            Body = message.Body,
            CreatedAt = message.CreatedAt
        });
    }
}
