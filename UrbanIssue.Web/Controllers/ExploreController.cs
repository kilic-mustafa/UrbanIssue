using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;

namespace UrbanIssue.Web.Controllers;

/// <summary>Public feed and map of public incidents. Placeholder until task M3.</summary>
[AllowAnonymous]
public class ExploreController : Controller
{
    public IActionResult Index() => this.ComingSoon("Nav_Explore");

    public IActionResult Map() => this.ComingSoon("Nav_Explore");
}
