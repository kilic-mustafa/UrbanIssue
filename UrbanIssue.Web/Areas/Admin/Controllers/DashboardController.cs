using Microsoft.AspNetCore.Mvc;

namespace UrbanIssue.Web.Areas.Admin.Controllers;

public class DashboardController : AdminBaseController
{
    // Empty dashboard. Statistics are built in task E4.
    public IActionResult Index() => View();
}
