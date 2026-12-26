using System.ComponentModel.DataAnnotations;

namespace UrbanIssue.Web.Models;

public class AssistantTurn
{
    public long Id { get; set; }
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    [MaxLength(500)] public required string Question { get; set; }
    public required string Reply { get; set; }
    public string? Link { get; set; }
    public bool UsedGemini { get; set; }
    public DateTime CreatedAt { get; set; }
}
