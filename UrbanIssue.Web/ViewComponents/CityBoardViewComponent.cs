using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.ViewComponents;

public class CityBoardViewComponent(CityService city) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(await city.Board(HttpContext.User.GetUserId(), null, HttpContext.RequestAborted));
}
