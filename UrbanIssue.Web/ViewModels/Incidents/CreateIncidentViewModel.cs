using System.ComponentModel.DataAnnotations;
using UrbanIssue.Web.Services;

namespace UrbanIssue.Web.ViewModels.Incidents;

public record CategoryOption(int Id, string Name, string Icon, string Tone);

public record DistrictOption(int Id, string Name);

public record CityOption(int Id, string Name, IReadOnlyList<DistrictOption> Districts);

/// <summary>Where the maps start and the rectangle of the city (appsettings.json → Map).</summary>
public record MapSettings(double Lat, double Lng, int Zoom, MapBounds Bounds);

/// <summary>
/// The report wizard (PROJECT_PLAN 8.3): what is posted, and the data the page needs. The coordinates travel as text
/// because the wizard writes them with a dot and the request culture (tr-TR) would read the dot as a thousands separator.
/// </summary>
public class CreateIncidentViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [Display(Name = "Field_Description")] // the length is checked by the service, which does not count spaces
    public string Description
    {
        get => description;
        set => description = value?.Replace("\r\n", "\n") ?? string.Empty;
    }

    private string description = string.Empty;

    public bool IsPublic { get; set; } = true;

    [Required(ErrorMessage = "Validation_Required")]
    public string? Latitude { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    public string? Longitude { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(IncidentReportService.MaxAddressLength, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Address")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    public int? CityId { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    public int? DistrictId { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    public int? CategoryId { get; set; }

    /// <summary>Hidden field filled by the map step; an enum name or empty (PROJECT_PLAN 6.9). Never shown to the citizen.</summary>
    public string? RoadClass { get; set; }

    public List<IFormFile> Photos { get; set; } = [];

    // ---- page data, not posted ----
    public List<CategoryOption> Categories { get; set; } = [];
    public List<CityOption> Cities { get; set; } = [];
    public MapSettings Map { get; set; } = null!;

    /// <summary>Why the last try failed (already translated), shown above the wizard.</summary>
    public string? ErrorMessage { get; set; }
}
