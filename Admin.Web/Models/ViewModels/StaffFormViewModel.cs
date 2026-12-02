using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Admin.Web.Models.ViewModels;

public class StaffFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "First name")]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    [Display(Name = "Last name")]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(30)]
    [Display(Name = "Phone number")]
    public string? Phone { get; set; }

    [Required]
    public string Role { get; set; } = string.Empty;

    [Display(Name = "Active (can log in)")]
    public bool IsActive { get; set; } = true;

    [StringLength(100, MinimumLength = 8, ErrorMessage = "The password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "Starting password")]
    public string? Password { get; set; }

    [ValidateNever]
    public bool IsCurrentUser { get; set; }

    [ValidateNever]
    public IReadOnlyList<string> Roles { get; set; } = [];

    public bool IsNew => Id is null;

    public string FullName => StaffNames.FullName(FirstName, LastName, Email);
}
