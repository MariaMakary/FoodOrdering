using System.Reflection;
using Admin.Web.Controllers;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class RatingsControllerTests
{
    private readonly IRatingService _ratings = Substitute.For<IRatingService>();
    private readonly RatingsController _controller;

    public RatingsControllerTests()
    {
        _controller = new RatingsController(_ratings);
    }

    [Fact]
    public void RatingsController_ShouldOnlyLetAdminsAndManagersIn()
    {
        typeof(RatingsController).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull()
            .Policy.ShouldBe(AdminPolicies.CanViewReports);
    }

    [Fact]
    public async Task Dish_ShouldReturnNotFound_WhenTheDishDoesNotExist()
    {
        Guid dishId = Guid.NewGuid();
        _ratings.GetDishRatingsAsync(dishId, Arg.Any<CancellationToken>()).Returns((DishRatingsViewModel?)null);

        IActionResult result = await _controller.Dish(dishId, CancellationToken.None);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Dish_ShouldShowTheDishRatings_WhenTheDishExists()
    {
        Guid dishId = Guid.NewGuid();
        var dish = new DishRatingsViewModel { DishId = dishId, DishName = "Shawarma" };
        _ratings.GetDishRatingsAsync(dishId, Arg.Any<CancellationToken>()).Returns(dish);

        IActionResult result = await _controller.Dish(dishId, CancellationToken.None);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(dish);
    }

    [Fact]
    public async Task Index_ShouldPassTheFiltersAndPageToTheService()
    {
        Guid dishId = Guid.NewGuid();
        var list = new RatingsListViewModel();
        _ratings.GetRatingsAsync(dishId, 2, 3, Arg.Any<CancellationToken>()).Returns(list);

        IActionResult result = await _controller.Index(dishId, 2, CancellationToken.None, page: 3);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(list);
    }
}
