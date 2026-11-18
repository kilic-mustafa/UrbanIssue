using System.ComponentModel.DataAnnotations;

namespace UrbanIssue.Web.ViewModels.Profile;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [Display(Name = "Field_FullName")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Validation_MaxLength")]
    [RegularExpression(@"^[0-9+()\-\s]*$", ErrorMessage = "Validation_Phone")]
    [Display(Name = "Field_Phone")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Validation_Required")]
    [RegularExpression("^(tr|en)$", ErrorMessage = "Validation_Required")]
    [Display(Name = "Field_Language")]
    public string Language { get; set; } = "tr";

    // Read-only display data (not bound from the form)
    /// <summary>The saved name for the side card; FullName holds what is typed in the form and may be invalid.</summary>
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? InstitutionName { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ReportCount { get; set; }
    public int SolvedCount { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Validation_Required")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_CurrentPassword")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [StringLength(100, ErrorMessage = "Validation_MaxLength")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_NewPassword")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation_Required")]
    [Compare(nameof(NewPassword), ErrorMessage = "Validation_PasswordMatch")]
    [DataType(DataType.Password)]
    [Display(Name = "Field_PasswordConfirm")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
