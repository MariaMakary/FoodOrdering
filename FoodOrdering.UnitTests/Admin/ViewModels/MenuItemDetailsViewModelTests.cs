using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class MenuItemDetailsViewModelTests
{
    [Fact]
    public void ExtrasText_ShouldJoinTheExtraNamesWithDots()
    {
        var dish = new MenuItemDetailsViewModel
        {
            Name = "Chicken Burger",
            Extras = [new MenuItemExtraViewModel("Extra cheese", 1m), new MenuItemExtraViewModel("Bacon", 1.5m)]
        };

        dish.ExtrasText.ShouldBe("Extra cheese · Bacon");
    }

    [Fact]
    public void ExtrasText_ShouldSayNoExtras_WhenTheDishHasNone()
    {
        new MenuItemDetailsViewModel { Name = "Fattoush" }.ExtrasText.ShouldBe("No extras");
    }

    [Theory]
    [InlineData("falafel wrap", "F")]
    [InlineData("Mint Lemonade", "M")]
    [InlineData("", "?")]
    public void Initial_ShouldBeTheFirstLetterInUpperCase(string name, string initial)
    {
        new MenuItemDetailsViewModel { Name = name }.Initial.ShouldBe(initial);
    }

    [Fact]
    public void Tint_ShouldBeOneOfTheBrandTintsAndStayTheSameForTheSameName()
    {
        string first = new MenuItemDetailsViewModel { Name = "Halloumi Wrap" }.Tint;
        string second = new MenuItemDetailsViewModel { Name = "Halloumi Wrap" }.Tint;

        first.ShouldBeOneOf("zest", "basil", "peel");
        second.ShouldBe(first);
    }

    [Fact]
    public void Tint_ShouldUseEveryTint_WhenNamesDiffer()
    {
        string[] names = ["A", "B", "C"];

        names.Select(n => new MenuItemDetailsViewModel { Name = n }.Tint).ShouldBe(["peel", "zest", "basil"]);
    }
}
