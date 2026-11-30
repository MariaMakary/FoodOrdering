using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.CanViewReports)]
public class RatingsController(IRatingService ratings) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid? dishId, int? stars, CancellationToken ct, int page = 1) =>
        View(await ratings.GetRatingsAsync(dishId, stars, page, ct));

    [HttpGet("Ratings/Dish/{dishId:guid}")]
    public async Task<IActionResult> Dish(Guid dishId, CancellationToken ct)
    {
        DishRatingsViewModel? dish = await ratings.GetDishRatingsAsync(dishId, ct);
        return dish is null ? NotFound() : View(dish);
    }
}
