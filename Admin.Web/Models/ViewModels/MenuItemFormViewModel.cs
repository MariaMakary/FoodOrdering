using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Admin.Web.Models.ViewModels;

public class MenuItemFormViewModel
{
    private const long BytesPerMegabyte = 1024 * 1024;

    public Guid? Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    public const string PriceMessage = "The price must be between $0.01 and $10,000.";

    [Range(typeof(decimal), "0.01", "10000", ParseLimitsInInvariantCulture = true, ErrorMessage = PriceMessage)]
    public decimal Price { get; set; }

    [Display(Name = "Category")]
    [Required(ErrorMessage = "Choose a category.")]
    public Guid? CategoryId { get; set; }

    [Display(Name = "Vegetarian")]
    public bool IsVegetarian { get; set; }

    [Display(Name = "Available")]
    public bool IsAvailable { get; set; } = true;

    [Display(Name = "Photo")]
    public IFormFile? Photo { get; set; }

    [ValidateNever]
    public long MaxPhotoBytes { get; set; }

    public string MaxPhotoText => MaxPhotoBytes >= BytesPerMegabyte && MaxPhotoBytes % BytesPerMegabyte == 0
        ? $"{MaxPhotoBytes / BytesPerMegabyte} MB"
        : $"{Math.Ceiling(MaxPhotoBytes / 1024m)} KB";

    [ValidateNever]
    public string? PhotoUrl { get; set; }

    public List<MenuItemExtraFormViewModel> Extras { get; set; } = [];

    [ValidateNever]
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
}

public class MenuItemExtraFormViewModel
{
    public Guid? Id { get; set; }

    [StringLength(100)]
    public string? Name { get; set; }

    [Range(typeof(decimal), "0", "1000")]
    public decimal Price { get; set; }
}
