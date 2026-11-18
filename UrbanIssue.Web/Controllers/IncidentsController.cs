using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Controllers;

/// <summary>
/// Citizen incidents. Placeholder until task M1 (list, wizard, details).
/// Every incident query here must filter with <c>i.CitizenId == currentUserId</c> (PROJECT_PLAN 6.7).
/// </summary>
[Authorize(Roles = AppRoles.Citizen)]
public class IncidentsController : Controller
{
    public IActionResult Index() => this.ComingSoon("Nav_MyIssues");

    public IActionResult Create() => this.ComingSoon("Nav_Report");
}
