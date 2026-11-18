using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

// Placeholder until the real pages are built (see PROJECT_PLAN section 12). Replace the actions, keep the base class.
public class IncidentsController : AdminBaseController
{
    public IActionResult Index() => this.ComingSoon("Panel_AllIssues", "Panel_General");
}
