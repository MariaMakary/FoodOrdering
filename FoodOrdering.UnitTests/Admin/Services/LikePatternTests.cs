using Admin.Web.Repositories;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class LikePatternTests
{
    [Theory]
    [InlineData("burger", "%burger%")]
    [InlineData("  burger ", "%burger%")]
    [InlineData("50%", @"%50\%%")]
    [InlineData("a_b", @"%a\_b%")]
    [InlineData(@"c:\x", @"%c:\\x%")]
    public void Contains_ShouldMatchTheTextLiterally_WhenItHasWildcards(string text, string expected)
    {
        LikePattern.Contains(text).ShouldBe(expected);
    }
}
