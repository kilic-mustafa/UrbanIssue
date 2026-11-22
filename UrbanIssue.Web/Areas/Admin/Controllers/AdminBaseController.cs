using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

/// <summary>
/// Base class of every controller in the Admin area. Only SuperAdmin can use it.
/// Record ids in admin actions are read only from the route ([FromRoute]).
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public abstract class AdminBaseController : Controller
{
    /// <summary>
    /// Goes back to <paramref name="returnUrl"/> when it is a local page (never an outside address),
    /// otherwise to the given action of the current controller.
    /// </summary>
    protected IActionResult RedirectToLocalOr(string? returnUrl, string action, object? routeValues = null)
        => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(action, routeValues);
}
