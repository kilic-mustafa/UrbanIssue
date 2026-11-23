using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Institution;
using UrbanIssue.Web.ViewModels.Messages;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

/// <summary>
/// Messages of the institution panel (PROJECT_PLAN 6.6): every incident of the institution that is active, or closed but has a conversation, with the
/// citizen who reported it. The institution users share the conversations of their institution. Closed conversations can be read, not continued.
/// </summary>
public class MessagesController(
    AppDbContext db,
    IncidentManagementService management,
    NotificationService notifications) : InstitutionBaseController
{
    private static readonly IncidentStatus[] Open = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    /// <summary>The list; on a wide screen the right side asks to pick an incident.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
        => View(new InstitutionMessagesViewModel { Threads = await ThreadsAsync(ct) });

    /// <summary>The conversation of one incident. Opening it reads the "new message" notifications of the user for that incident.</summary>
    [HttpGet]
    public async Task<IActionResult> Thread(int id, CancellationToken ct)
    {
        var institutionId = CurrentInstitutionId;
        var incident = await db.Incidents.AsNoTracking()
            .Include(i => i.Category).Include(i => i.Citizen)
            .Include(i => i.Messages).ThenInclude(m => m.Sender)
            .FirstOrDefaultAsync(i => i.Id == id && i.InstitutionId == institutionId && (Open.Contains(i.Status) || i.Messages.Any()), ct);
        if (incident is null) return NotFound(); // another institution's incident, or closed without a conversation (never revealed)

        await notifications.MarkIncidentMessagesReadAsync(User.GetUserId()!, id, ct);

        return View(nameof(Index), new InstitutionMessagesViewModel
        {
            Threads = await ThreadsAsync(ct),
            Selected = new InstitutionThreadView
            {
                IncidentId = incident.Id,
                CategoryName = StatusHelper.CategoryName(incident.Category),
                CitizenName = incident.Citizen.FullName,
                IsClosed = !Open.Contains(incident.Status),
                Messages = incident.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                    .Select(m => new ChatMessage(m.IsFromInstitution, m.Sender.FullName, m.Body, m.CreatedAt)).ToList()
            }
        });
    }

    /// <summary>Writes to the citizen of an active incident of the institution, then returns to the conversation. The citizen gets a notification.</summary>
    [HttpPost]
    public async Task<IActionResult> Send(int id, string? body, CancellationToken ct)
    {
        var status = await db.Incidents.AsNoTracking().Where(i => i.Id == id && i.InstitutionId == CurrentInstitutionId)
            .Select(i => (IncidentStatus?)i.Status).FirstOrDefaultAsync(ct);
        if (status is null) return NotFound();
        if (!Open.Contains(status.Value))
        {
            this.SetToast("Messages_ClosedNote", "warn"); // a closed conversation is read-only
            return RedirectToAction(nameof(Thread), new { id });
        }

        var result = await management.SendMessageAsync(id, CurrentInstitutionId, User.GetUserId()!, body, ct);
        if (result.Status == ManageStatus.NotFound) return NotFound();
        if (result.Succeeded) this.SetToast("Chat_Sent");
        else this.SetToast("Validation_Required", "warn");
        return RedirectToAction(nameof(Thread), new { id });
    }

    /// <summary>The incidents of the institution with a conversation or still active; open ones first, the latest activity first.</summary>
    private async Task<List<InstitutionThreadRow>> ThreadsAsync(CancellationToken ct)
    {
        var institutionId = CurrentInstitutionId;
        var userId = User.GetUserId()!;
        var english = CultureHelper.IsEnglish;

        var rows = await db.Incidents.AsNoTracking()
            .Where(i => i.InstitutionId == institutionId && (Open.Contains(i.Status) || i.Messages.Any()))
            .Select(i => new
            {
                i.Id, i.Status, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, Tone = i.Category.ColorKey, Citizen = i.Citizen.FullName, i.UpdatedAt,
                Last = i.Messages.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Select(m => new { m.Body, m.CreatedAt }).FirstOrDefault()
            })
            .ToListAsync(ct);

        var unread = (await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && !n.IsRead && n.Type == NotificationType.NewMessage && n.IncidentId != null)
            .Select(n => n.IncidentId!.Value).Distinct().ToListAsync(ct)).ToHashSet();

        return rows
            .Select(r => new InstitutionThreadRow(r.Id, english ? r.NameEn : r.NameTr, r.Icon, r.Tone, r.Citizen, r.Last?.Body, r.Last?.CreatedAt ?? r.UpdatedAt,
                unread.Contains(r.Id), !Open.Contains(r.Status)))
            .OrderBy(t => t.IsClosed).ThenByDescending(t => t.LastAt).ThenByDescending(t => t.IncidentId)
            .ToList();
    }
}
