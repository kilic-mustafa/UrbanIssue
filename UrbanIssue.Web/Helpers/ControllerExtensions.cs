using Microsoft.AspNetCore.Mvc;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Helpers;

public static class ControllerExtensions
{
    /// <summary>Shows the "Coming soon" placeholder for pages that are built in a later task.</summary>
    public static ViewResult ComingSoon(this Controller controller, string titleKey, string? crumbKey = null)
        => controller.View("~/Views/Shared/ComingSoon.cshtml",
            new ComingSoonViewModel(titleKey, controller.User.UsesPanelLayout(), crumbKey));

    /// <summary>
    /// Shows a one-time toast on the next page. The text is looked up by <paramref name="resourceKey"/> when that page is
    /// rendered, so it follows a language change made in the same request (profile language, login). Named placeholders
    /// are passed as an anonymous object, e.g. <c>new { name = "Elif" }</c>. Kinds: ok, info, warn, err.
    /// </summary>
    public static void SetToast(this Controller controller, string resourceKey, string kind = "ok", object? args = null)
    {
        controller.TempData["Toast"] = resourceKey;
        controller.TempData["ToastKind"] = kind;
        if (args is null)
        {
            controller.TempData.Remove("ToastArgs");
            return;
        }
        var values = args.GetType().GetProperties()
            .ToDictionary(p => p.Name, p => Convert.ToString(p.GetValue(args), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
        controller.TempData["ToastArgs"] = System.Text.Json.JsonSerializer.Serialize(values);
    }
}
