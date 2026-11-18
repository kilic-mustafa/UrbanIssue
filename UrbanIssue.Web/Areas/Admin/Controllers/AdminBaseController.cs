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
}
