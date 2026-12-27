using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Messages;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// The citizen's conversations with the institutions (PROJECT_PLAN 6.6): the active incidents that have an institution are listed
/// (closed ones only when they have a conversation, read-only), and the chosen one opens its conversation. Only the owner can open or write; the detail page of an incident has no messaging.
/// Every incident query filters with <c>i.CitizenId == currentUserId</c> (6.7).
/// </summary>
[Authorize(Roles = AppRoles.Citizen)]
public class MessagesController(
    AppDbContext db,
    IncidentMessageService messages,
    NotificationService notifications,
    IStringLocalizer<SharedResource> localizer) : Controller
{
    private static readonly IncidentStatus[] Open = [IncidentStatus.New, IncidentStatus.UnderReview, IncidentStatus.InProgress];

    /// <summary>The list; on a wide screen the right side asks to pick an incident.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
        => View(new MessagesViewModel { Threads = await ThreadsAsync(ct) });

    [HttpGet]
    public async Task<IActionResult> Assistant(CancellationToken ct)
    {
        var user = User.GetUserId()!;
        var history = await db.AssistantTurns.AsNoTracking().Where(t => t.UserId == user)
            .OrderByDescending(t => t.Id).Take(50).ToListAsync(ct);
        history.Reverse();
        return View(nameof(Index), new MessagesViewModel { Threads = await ThreadsAsync(ct), AssistantHistory = history });
    }

    /// <summary>The same conversation as a fragment, for the chat box that opens over any page (urban-chat.js).</summary>
    [HttpGet]
    public async Task<IActionResult> AssistantPanel(CancellationToken ct)
    {
        var user = User.GetUserId()!;
        var history = await db.AssistantTurns.AsNoTracking().Where(t => t.UserId == user)
            .OrderByDescending(t => t.Id).Take(50).ToListAsync(ct);
        history.Reverse();
        ViewData["Popup"] = Request.Headers["X-Chat-Popup"] != "0"; // the Messages page asks for its own look
        return PartialView("_AssistantChat", history);
    }

    private bool FromChatBox => Request.Headers.XRequestedWith == "XMLHttpRequest";

    [HttpPost, EnableRateLimiting(AssistantController.RateLimit)]
    public async Task<IActionResult> AskAssistant([FromServices] AssistantChat chat, string? question, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(question) || question.Length > 500) return BadRequest();
        await chat.Send(User.GetUserId()!, question.Trim(), ct);
        return FromChatBox ? await AssistantPanel(ct) : RedirectToAction(nameof(Assistant));
    }

    [HttpPost]
    public async Task<IActionResult> ClearAssistant(CancellationToken ct)
    {
        var user = User.GetUserId()!;
        await db.AssistantTurns.Where(t => t.UserId == user).ExecuteDeleteAsync(ct);
        return FromChatBox ? await AssistantPanel(ct) : RedirectToAction(nameof(Assistant));
    }

    /// <summary>The conversation of one incident. Opening it reads its "new message" notifications.</summary>
    [HttpGet]
    public async Task<IActionResult> Thread(int id, CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var incident = await db.Incidents.AsNoTracking()
            .Include(i => i.Category).Include(i => i.Institution)
            .Include(i => i.Messages).ThenInclude(m => m.Sender).ThenInclude(u => u.Institution)
            .FirstOrDefaultAsync(i => i.Id == id && i.CitizenId == userId && i.InstitutionId != null && (Open.Contains(i.Status) || i.Messages.Any()), ct);
        if (incident is null) return NotFound(); // not yours, no institution yet, or closed without a conversation

        await notifications.MarkIncidentMessagesReadAsync(userId, id, ct);

        var you = localizer["Chat_You"].Value;
        var fallback = localizer["Role_InstitutionUser"].Value;
        return View(nameof(Index), new MessagesViewModel
        {
            Threads = await ThreadsAsync(ct),
            Selected = new ThreadView
            {
                IncidentId = incident.Id,
                CategoryName = StatusHelper.CategoryName(incident.Category),
                InstitutionId = incident.InstitutionId!.Value,
                IsClosed = !Open.Contains(incident.Status),
                InstitutionName = incident.Institution!.Name,
                InstitutionLogoPath = incident.Institution.LogoPath,
                Messages = incident.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                    .Select(m => new ChatMessage(!m.IsFromInstitution, m.IsFromInstitution ? m.Sender.Institution?.Name ?? fallback : you, m.Body, m.CreatedAt)).ToList()
            }
        });
    }

    /// <summary>Writes to the institution of the citizen's own active incident, then returns to the conversation.</summary>
    [HttpPost]
    public async Task<IActionResult> Send(int id, string? body, CancellationToken ct)
    {
        switch (await messages.SendFromCitizenAsync(User.GetUserId()!, id, body, ct))
        {
            case SendMessageOutcome.NotFound:
                return NotFound();
            case SendMessageOutcome.NoInstitution:
            case SendMessageOutcome.Closed:
                this.SetToast("Chat_NoInstitution", "warn");
                return RedirectToAction(nameof(Index));
            case SendMessageOutcome.Sent:
                this.SetToast("Chat_Sent");
                break;
            default:
                this.SetToast("Validation_Required", "warn");
                break;
        }
        return RedirectToAction(nameof(Thread), new { id });
    }

    /// <summary>Incidents that have a conversation (at least one message), the one with the latest activity first. A conversation is started from the incident page (Thread).</summary>
    private async Task<List<ThreadRow>> ThreadsAsync(CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var english = CultureHelper.IsEnglish;

        var rows = await db.Incidents.AsNoTracking()
            .Where(i => i.CitizenId == userId && i.InstitutionId != null && i.Messages.Any())
            .Select(i => new
            {
                i.Status,
                i.Id, i.Category.NameTr, i.Category.NameEn, i.Category.Icon, Tone = i.Category.ColorKey, Institution = i.Institution!.Name, i.UpdatedAt,
                Last = i.Messages.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Select(m => new { m.Body, m.CreatedAt }).FirstOrDefault()
            })
            .ToListAsync(ct);

        var unread = (await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && !n.IsRead && n.Type == NotificationType.NewMessage && n.IncidentId != null)
            .Select(n => n.IncidentId!.Value).Distinct().ToListAsync(ct)).ToHashSet();

        return rows
            .Select(r => new ThreadRow(r.Id, english ? r.NameEn : r.NameTr, r.Icon, r.Tone, r.Institution, r.Last?.Body, r.Last?.CreatedAt ?? r.UpdatedAt, unread.Contains(r.Id), !Open.Contains(r.Status)))
            .OrderBy(t => t.IsClosed).ThenByDescending(t => t.LastAt).ThenByDescending(t => t.IncidentId)
            .ToList();
    }
}
