using Client.Web.Services;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class CategoryIconsTests
{
    [Theory]
    [InlineData("Burgers", "burger")]
    [InlineData("Wraps & Sandwiches", "wrap")]
    [InlineData("SALADS", "salad")]
    [InlineData("Fries and sides", "side")]
    [InlineData("Fresh juice", "drink")]
    [InlineData("Grill plates", "plate")]
    public void Of_ShouldPickTheIcon_WhenTheNameHasAKnownWord(string name, string icon)
    {
        CategoryIcons.Of(name).ShouldBe(icon);
    }

    [Fact]
    public void Of_ShouldUseTheLetter_WhenTheNameHasNoKnownWord()
    {
        CategoryIcons.Of("Desserts").ShouldBe(CategoryIcons.Letter);
    }
}
