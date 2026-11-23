using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace UrbanIssue.Web.ViewModels.Home;

/// <summary>
/// Model of the contact page (PROJECT_PLAN 8.3, 7.1). The messages are stored as <c>ContactMessage</c> rows and read by the administrator.
/// Validation messages and display names are resource keys (localized by the DataAnnotations localizer).
/// </summary>
public class ContactViewModel
{
    public const int NameMax = 100;
    public const int EmailMax = 256;
    public const int SubjectMax = 150;
    public const int BodyMax = 2000;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(NameMax, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_FullName")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [EmailAddress(ErrorMessage = "Validation_Email")]
    [StringLength(EmailMax, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(SubjectMax, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Subject")]
    public string Subject { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(BodyMax, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_Message")]
    public string Body { get; set; } = string.Empty;

    /// <summary>Honeypot: a field no person sees or fills. A bot that fills it gets a "sent" page and nothing is stored.</summary>
    public string? Website { get; set; }

    /// <summary>The address on the e-mail card (<c>Contact:Email</c>); never read from the request.</summary>
    [BindNever]
    public string? ContactEmail { get; set; }

    /// <summary>The message was just sent: the page shows the thank-you card instead of the form.</summary>
    [BindNever]
    public bool Sent { get; set; }
}
