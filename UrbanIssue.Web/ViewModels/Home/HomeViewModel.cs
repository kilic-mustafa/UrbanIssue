namespace UrbanIssue.Web.ViewModels.Home;

/// <summary>The solved incident shown in the phone mock-up of the landing page (public ones only): always the oldest one that has before and after photos.</summary>
public record HomeShowcase(int Id, string CategoryName, string CategoryIcon, string DistrictName, string? InstitutionName, string BeforePhotoPath, string AfterPhotoPath);

/// <summary>Landing page: platform counters and the phone mock-up (PROJECT_PLAN 8.3). Only counts and one public incident are exposed.</summary>
public class HomeViewModel
{
    public int TotalReports { get; set; }
    public int SolvedReports { get; set; }
    public int ActiveInstitutions { get; set; }

    /// <summary>The most recently solved public incidents (cards of the "Recently solved" section).</summary>
    public List<UrbanIssue.Web.ViewModels.Shared.IssueCardViewModel> Recent { get; set; } = [];

    /// <summary>Null while no public incident has been solved with an "after" photo.</summary>
    public HomeShowcase? Showcase { get; set; }
}
