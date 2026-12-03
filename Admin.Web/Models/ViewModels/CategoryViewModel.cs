using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Admin.Web.Models.ViewModels;

public class CategoryViewModel
{
    public Guid Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Position on the menu")]
    [Range(0, 1000)]
    public int SortOrder { get; set; }

    [ValidateNever]
    public int DishCount { get; set; }

    [ValidateNever]
    public bool HasOldDishes { get; set; }
}
