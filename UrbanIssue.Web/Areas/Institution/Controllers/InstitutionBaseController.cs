using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.Areas.Institution.Controllers;

/// <summary>
/// Base class of every controller in the Institution area (PROJECT_PLAN 6.7).
/// Every incident query in this area must filter with <c>i.InstitutionId == CurrentInstitutionId</c>.
/// The institution is read from the sign-in claim only, never from a form, query string or route.
/// When a record belongs to another institution return <c>NotFound()</c>, not <c>Forbid()</c>.
/// </summary>
[Area("Institution")]
[Authorize(Roles = AppRoles.InstitutionUser)]
public abstract class InstitutionBaseController : Controller
{
    /// <summary>Institution of the signed-in user. Valid only after the action filter has run.</summary>
    protected int CurrentInstitutionId => User.GetInstitutionId()
        ?? throw new InvalidOperationException("The signed-in institution user has no institution claim.");

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        // An institution user without an institution claim must not see anything.
        if (User.GetInstitutionId() is null)
        {
            context.Result = Forbid();
            return;
        }
        base.OnActionExecuting(context);
    }
}
