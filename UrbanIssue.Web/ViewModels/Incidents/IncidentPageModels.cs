using UrbanIssue.Web.Models.Enums;

namespace UrbanIssue.Web.ViewModels.Incidents;

/// <summary>"Gönderildi" screen: the tracking number and where the report went (InstitutionName null = admin queue).</summary>
public record CreatedViewModel(int Id, string? InstitutionName, string? InstitutionLogoPath, int? InstitutionId);

/// <summary>"Desteğin kaydedildi" screen after a support was given from the duplicate hint.</summary>
public record SupportSavedViewModel(int Id, string CategoryName, string CategoryIcon, string CategoryTone, string Address, IncidentStatus Status, int SupportCount);
