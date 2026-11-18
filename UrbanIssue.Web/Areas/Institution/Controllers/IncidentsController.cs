using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

// Placeholder until the real pages are built (see PROJECT_PLAN section 12). Replace the actions, keep the base class.
public class IncidentsController : InstitutionBaseController
{
    public IActionResult Index() => this.ComingSoon("Panel_Requests", "Panel_General");
    public IActionResult Map() => this.ComingSoon("Panel_Map", "Panel_General");
}
