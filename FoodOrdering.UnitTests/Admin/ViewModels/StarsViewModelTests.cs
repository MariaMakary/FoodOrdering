using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class StarsViewModelTests
{
    [Theory]
    [InlineData(5, "100%")]
    [InlineData(4, "80%")]
    [InlineData(4.3, "86%")]
    [InlineData(1, "20%")]
    [InlineData(0, "0%")]
    public void FillWidth_ShouldBeTheShareOfFiveStars(double value, string width)
    {
        new StarsViewModel(value).FillWidth.ShouldBe(width);
    }

    [Theory]
    [InlineData(7, "100%")]
    [InlineData(-2, "0%")]
    [InlineData(double.NaN, "0%")]
    public void FillWidth_ShouldStayBetweenNoStarsAndFiveStars_WhenTheValueIsOutOfRange(double value, string width)
    {
        new StarsViewModel(value).FillWidth.ShouldBe(width);
    }

    [Theory]
    [InlineData(4, "4 out of 5 stars")]
    [InlineData(4.3, "4.3 out of 5 stars")]
    [InlineData(4.25, "4.3 out of 5 stars")]
    public void Label_ShouldReadTheValueOutOfFiveStars(double value, string label)
    {
        new StarsViewModel(value).Label.ShouldBe(label);
    }

    [Fact]
    public void Glyphs_ShouldBeFiveStars()
    {
        new StarsViewModel(3).Glyphs.ShouldBe("★★★★★");
    }

    [Fact]
    public void Large_ShouldBeOff_WhenNotAskedFor()
    {
        new StarsViewModel(3).Large.ShouldBeFalse();
    }
}
