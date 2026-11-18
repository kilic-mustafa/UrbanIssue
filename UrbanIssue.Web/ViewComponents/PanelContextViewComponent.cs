using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.ViewComponents;

/// <summary>Context area of the panel top bar: the institution logo and name, or the admin panel title.</summary>
public class PanelContextViewComponent(AppDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.IsInRole(AppRoles.SuperAdmin)) return View(new PanelContextViewModel(null, true));

        var institutionId = UserClaimsPrincipal.GetInstitutionId();
        var institution = institutionId is null
            ? null
            : await db.Institutions.AsNoTracking().Where(i => i.Id == institutionId)
                .Select(i => new InstitutionLogoViewModel(i.Name, i.LogoPath, 40, i.Id)).FirstOrDefaultAsync();
        return View(new PanelContextViewModel(institution, false));
    }
}

public record PanelContextViewModel(InstitutionLogoViewModel? Institution, bool IsAdmin);
