using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.ViewModels.Admin;

// View models of the admin panel (task E1). Display names and validation messages are resource keys; the framework
// translates them (DataAnnotationLocalizerProvider). Record ids never come from the form: they are [BindNever] and are
// read from the route by the actions.

/// <summary>One page of a list (20 per page, PROJECT_PLAN 10).</summary>
public class PagedList<T>
{
    public const int DefaultPageSize = 20;

    public List<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public int From => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int To => Math.Min(TotalCount, Page * PageSize);

    /// <summary>Loads one page. A page number past the end shows the last page; below 1 shows the first.</summary>
    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> query, int page, CancellationToken ct = default, int pageSize = DefaultPageSize)
    {
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var current = Math.Clamp(page, 1, pages);
        var items = await query.Skip((current - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedList<T> { Items = items, Page = current, PageSize = pageSize, TotalCount = total };
    }

    public PagerViewModel ToPager(string action, IDictionary<string, string?>? routeValues = null)
        => new(Page, TotalPages, From, To, TotalCount, action, routeValues ?? new Dictionary<string, string?>());
}

/// <summary>Model of the pager partial. <see cref="RouteValues"/> keep the active filters in the page links.</summary>
public record PagerViewModel(int Page, int TotalPages, int From, int To, int TotalCount, string Action, IDictionary<string, string?> RouteValues);

/// <summary>An active / passive switch in a list row (partial _ToggleSwitch). Posts to <see cref="Action"/> with the id in the route.</summary>
public record ToggleSwitchViewModel(string Action, string Id, bool IsActive);

// ---------------- Institutions ----------------

public record InstitutionListItem(
    int Id, string Name, string? Description, string? LogoPath, string? ContactEmail, string? ContactPhone,
    int UserCount, int RuleCount, int OpenIncidentCount, bool IsActive);

public class InstitutionListViewModel
{
    public PagedList<InstitutionListItem> Institutions { get; init; } = new();
}

public class InstitutionFormViewModel
{
    [BindNever] public int? Id { get; set; }

    /// <summary>The saved logo of the institution being edited (for the preview). Not bound from the form.</summary>
    [BindNever] public string? CurrentLogoPath { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(150, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Admin_InstName")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Description")]
    public string? Description { get; set; }

    [EmailAddress(ErrorMessage = "Validation_Email")]
    [StringLength(256, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Admin_ContactEmail")]
    public string? ContactEmail { get; set; }

    [StringLength(30, ErrorMessage = "Validation_MaxLength")]
    [RegularExpression(@"^[0-9+()\-\s]*$", ErrorMessage = "Validation_Phone")]
    [Display(Name = "Admin_ContactPhone")]
    public string? ContactPhone { get; set; }

    /// <summary>A new logo (replaces the current one).</summary>
    public IFormFile? Logo { get; set; }

    /// <summary>"Remove" was pressed: clears the logo when no new file is uploaded.</summary>
    public bool RemoveLogo { get; set; }
}

public record InstitutionUserRow(string Id, string FullName, string Email, bool IsActive);

public record InstitutionStats(int Total, int Open, int Solved, double? AverageRating);

public class InstitutionDetailsViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? ContactEmail { get; init; }
    public string? ContactPhone { get; init; }
    public string? LogoPath { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public InstitutionStats Stats { get; init; } = new(0, 0, 0, null);
    public List<InstitutionUserRow> Users { get; init; } = [];
    public List<RuleRowViewModel> Rules { get; init; } = [];
}

// ---------------- Institution users ----------------

public record InstitutionUserListItem(string Id, string FullName, string Email, string InstitutionName, DateTime CreatedAt, bool IsActive);

public class InstitutionUserListViewModel
{
    public PagedList<InstitutionUserListItem> Users { get; init; } = new();
}

public class InstitutionUserCreateViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_FullName")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [EmailAddress(ErrorMessage = "Validation_Email")]
    [StringLength(256, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [Display(Name = "Admin_Institution")]
    public int? InstitutionId { get; set; }

    /// <summary>Chosen by the admin and handed to the user (there is no e-mail). Shown as plain text on purpose.</summary>
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Admin_TempPassword")]
    public string TemporaryPassword { get; set; } = string.Empty;

    /// <summary>Local page to go back to after saving (the institution page the form was opened from).</summary>
    public string? ReturnUrl { get; set; }

    [BindNever] public List<SelectListItem> Institutions { get; set; } = [];
}

public class InstitutionUserEditViewModel
{
    [BindNever] public string Id { get; set; } = string.Empty;

    /// <summary>The e-mail address cannot be changed (it is the login). Not bound from the form.</summary>
    [BindNever] public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_FullName")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [Display(Name = "Admin_Institution")]
    public int? InstitutionId { get; set; }

    [BindNever] public List<SelectListItem> Institutions { get; set; } = [];
}

public class ResetPasswordViewModel
{
    [BindNever] public string Id { get; set; } = string.Empty;
    [BindNever] public string FullName { get; set; } = string.Empty;
    [BindNever] public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_NewPassword")]
    public string NewPassword { get; set; } = string.Empty;
}

// ---------------- Categories ----------------

public record CategoryListItem(
    int Id, string NameTr, string NameEn, string Icon, string ColorKey, bool IsActive,
    string? DefaultInstitutionName, string? DefaultInstitutionLogo, int? DefaultInstitutionId, int IncidentCount,
    bool IsFirst, bool IsLast);

public class CategoryFormViewModel
{
    [BindNever] public int? Id { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(80, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Admin_NameTr")]
    public string NameTr { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(80, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Admin_NameEn")]
    public string NameEn { get; set; } = string.Empty;

    /// <summary>Bootstrap Icons class, e.g. "bi-trash3".</summary>
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(50, ErrorMessage = "Validation_MaxLength")]
    [RegularExpression(@"^bi-[a-z0-9]+(-[a-z0-9]+)*$", ErrorMessage = "Validation_Invalid")]
    [Display(Name = "Admin_Icon")]
    public string Icon { get; set; } = "bi-tag";

    [Required(ErrorMessage = "Validation_Required")]
    [RegularExpression("^(blue|coral|sun|mint|violet)$", ErrorMessage = "Validation_Invalid")]
    [Display(Name = "Admin_Tone")]
    public string ColorKey { get; set; } = "blue";

    [Display(Name = "Admin_DefaultInst")]
    public int? DefaultInstitutionId { get; set; }

    [BindNever] public List<SelectListItem> Institutions { get; set; } = [];
}

// ---------------- Routing rules ----------------

/// <summary>A rule as shown in the rule list and on the institution page. Names are already in the current language.</summary>
public record RuleRowViewModel(
    int Id, string CategoryName, string CategoryIcon, string CategoryTone,
    string CityName, string? DistrictName, RoadClass? RoadClass, string InstitutionName, DateTime CreatedAt);

/// <summary>Model of the rule table partial (rule list and institution page). The institution column is hidden on the institution page.</summary>
public record RuleTableViewModel(List<RuleRowViewModel> Rows, bool ShowInstitution);

public record RuleCategoryOption(int Id, string Name, string Icon, string Tone);

public record RuleDistrictOption(int Id, int CityId, string Name);

public class RuleListViewModel
{
    public PagedList<RuleRowViewModel> Rules { get; init; } = new();

    // Active filters (query string)
    public int? InstitutionId { get; init; }
    public int? CategoryId { get; init; }

    /// <summary>"all" = whole-city rules only, or a district id.</summary>
    public string? District { get; init; }

    /// <summary>"any" = general rules only (no road type), or a road type name.</summary>
    public string? Road { get; init; }

    public List<SelectListItem> Institutions { get; init; } = [];
    public List<SelectListItem> Categories { get; init; } = [];
    public List<SelectListItem> Districts { get; init; } = [];
}

public class RuleFormViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [Display(Name = "Admin_Institution")]
    public int? InstitutionId { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    [Display(Name = "Field_City")]
    public int? CityId { get; set; }

    /// <summary>Null = the whole city.</summary>
    [Display(Name = "Field_District")]
    public int? DistrictId { get; set; }

    /// <summary>Null = all road types.</summary>
    [Display(Name = "Field_RoadClass")]
    public RoadClass? RoadClass { get; set; }

    public List<int> CategoryIds { get; set; } = [];

    /// <summary>Local page to go back to after saving (the institution page the form was opened from).</summary>
    public string? ReturnUrl { get; set; }

    /// <summary>The form was opened from an institution page: the institution is fixed and shown as a card. Posted back as a hidden field.</summary>
    public bool InstitutionFixed { get; set; }

    [BindNever] public string? FixedInstitutionName { get; set; }

    [BindNever] public List<SelectListItem> Institutions { get; set; } = [];
    [BindNever] public List<SelectListItem> Cities { get; set; } = [];
    [BindNever] public List<RuleDistrictOption> Districts { get; set; } = [];
    [BindNever] public List<RuleCategoryOption> Categories { get; set; } = [];

    /// <summary>Rules that already own the requested area (shown after a conflict).</summary>
    [BindNever] public List<ConflictRow> Conflicts { get; set; } = [];
}

public record ConflictRow(string CategoryName, string InstitutionName);
