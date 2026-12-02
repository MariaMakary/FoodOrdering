using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class RatingsListViewModelTests
{
    [Fact]
    public void IsFiltered_ShouldBeFalse_WhenNoDishOrStarsAreChosen()
    {
        new RatingsListViewModel().IsFiltered.ShouldBeFalse();
    }

    [Fact]
    public void IsFiltered_ShouldBeTrue_WhenADishIsChosen()
    {
        new RatingsListViewModel { DishId = Guid.NewGuid() }.IsFiltered.ShouldBeTrue();
    }

    [Fact]
    public void IsFiltered_ShouldBeTrue_WhenStarsAreChosen()
    {
        new RatingsListViewModel { Stars = 4 }.IsFiltered.ShouldBeTrue();
    }

    [Fact]
    public void SelectedDishName_ShouldBeTheChosenDishName()
    {
        Guid dishId = Guid.NewGuid();
        var list = new RatingsListViewModel
        {
            DishId = dishId,
            Dishes = [new SelectListItem("Fattoush", Guid.NewGuid().ToString()), new SelectListItem("Shawarma", dishId.ToString())]
        };

        list.SelectedDishName.ShouldBe("Shawarma");
    }

    [Fact]
    public void SelectedDishName_ShouldBeNull_WhenNoDishIsChosen()
    {
        var list = new RatingsListViewModel { Dishes = [new SelectListItem("Fattoush", Guid.NewGuid().ToString())] };

        list.SelectedDishName.ShouldBeNull();
    }

    [Theory]
    [InlineData(0, "0 ratings")]
    [InlineData(1, "1 rating")]
    [InlineData(42, "42 ratings")]
    public void CountText_ShouldUseTheRightWord(int count, string text)
    {
        new RatingsListViewModel { TotalCount = count }.CountText.ShouldBe(text);
    }
}
