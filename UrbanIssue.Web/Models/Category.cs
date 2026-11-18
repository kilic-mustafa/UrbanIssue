namespace UrbanIssue.Web.Models;

public class Category
{
    public int Id { get; set; }
    public string NameTr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;

    /// <summary>Bootstrap Icons class, e.g. "bi-trash3".</summary>
    public string Icon { get; set; } = "bi-three-dots";

    /// <summary>Theme color key: blue, coral, sun, mint, violet.</summary>
    public string ColorKey { get; set; } = "blue";
    public int SortOrder { get; set; }

    /// <summary>Coordinator institution: receives the incident when no routing rule matches. Null = admin queue.</summary>
    public int? DefaultInstitutionId { get; set; }
    public Institution? DefaultInstitution { get; set; }
    public bool IsActive { get; set; } = true;
}
