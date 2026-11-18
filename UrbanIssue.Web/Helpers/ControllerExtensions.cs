using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Helpers;

public static class ControllerExtensions
{
    /// <summary>Shows the "Coming soon" placeholder for pages that are built in a later task.</summary>
    public static ViewResult ComingSoon(this Controller controller, string titleKey, string? crumbKey = null)
        => controller.View("~/Views/Shared/ComingSoon.cshtml",
            new ComingSoonViewModel(titleKey, controller.User.UsesPanelLayout(), crumbKey));

    /// <summary>Shows a one-time toast on the next page. <paramref name="message"/> is already localized. Kinds: ok, info, warn, err.</summary>
    public static void SetToast(this Controller controller, string message, string kind = "ok")
    {
        controller.TempData["Toast"] = message;
        controller.TempData["ToastKind"] = kind;
    }
}
