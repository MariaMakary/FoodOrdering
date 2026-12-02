using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class DishRatingsViewModelTests
{
    [Fact]
    public void StarBars_ShouldListFiveStarsFirstWithCountsAndPercents()
    {
        var dish = new DishRatingsViewModel { Count = 8, Distribution = [1, 0, 1, 2, 4] };

        dish.StarBars.ShouldBe(
        [
            new StarBarViewModel(5, 4, 50),
            new StarBarViewModel(4, 2, 25),
            new StarBarViewModel(3, 1, 13),
            new StarBarViewModel(2, 0, 0),
            new StarBarViewModel(1, 1, 13)
        ]);
    }

    [Fact]
    public void StarBars_ShouldBeAllZero_WhenTheDishHasNoRatings()
    {
        var dish = new DishRatingsViewModel { Count = 0, Distribution = [0, 0, 0, 0, 0] };

        dish.StarBars.Select(b => b.Stars).ShouldBe([5, 4, 3, 2, 1]);
        dish.StarBars.ShouldAllBe(b => b.Count == 0 && b.Percent == 0);
    }

    [Theory]
    [InlineData(4.3, "4.3")]
    [InlineData(5.0, "5.0")]
    [InlineData(null, "-")]
    public void AverageText_ShouldShowOneDecimal(double? average, string text)
    {
        new DishRatingsViewModel { Average = average }.AverageText.ShouldBe(text);
    }

    [Theory]
    [InlineData(1, "1 rating")]
    [InlineData(12, "12 ratings")]
    public void CountText_ShouldUseTheRightWord(int count, string text)
    {
        new DishRatingsViewModel { Count = count }.CountText.ShouldBe(text);
    }

    [Theory]
    [InlineData("Customers love the garlic sauce.", true)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void HasAiSummary_ShouldBeTrue_WhenTheSummaryHasText(string? summary, bool shown)
    {
        new DishRatingsViewModel { AiSummary = summary }.HasAiSummary.ShouldBe(shown);
    }

    [Theory]
    [InlineData("falafel wrap", "F")]
    [InlineData("", "?")]
    public void Initial_ShouldBeTheFirstLetterInUpperCase(string name, string initial)
    {
        new DishRatingsViewModel { DishName = name }.Initial.ShouldBe(initial);
    }
}
