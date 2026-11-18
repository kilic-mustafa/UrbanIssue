using System.ComponentModel.DataAnnotations;

namespace UrbanIssue.Web.ViewModels.Account;

// Validation messages and display names are resource keys; they are localized by the DataAnnotations localizer.

public class LoginViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [EmailAddress(ErrorMessage = "Validation_Email")]
    [Display(Name = "Field_Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_Password")]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; } = true;

    public string? ReturnUrl { get; set; }

    /// <summary>Sample accounts of the development-only quick login panel (never bound from the request).</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public List<DevLoginAccountViewModel> DevAccounts { get; set; } = [];
}

/// <summary>One of the sample accounts shown on the development-only login panel.</summary>
public record DevLoginAccountViewModel(string Email, string RoleKey, string Icon, string Tone, string? InstitutionName);

public class RegisterViewModel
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
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [Compare(nameof(Password), ErrorMessage = "Validation_PasswordMatch")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_PasswordConfirm")]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>Consent to the personal data notice (KVKK placeholder, PROJECT_PLAN 10). Checked on the server.</summary>
    public bool AcceptKvkk { get; set; }
}
