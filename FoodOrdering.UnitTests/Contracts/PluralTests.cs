using Shared.Contracts.Formatting;
using Shouldly;

namespace FoodOrdering.UnitTests.Contracts;

public class PluralTests
{
    [Theory]
    [InlineData(0, "0 dishes")]
    [InlineData(1, "1 dish")]
    [InlineData(2, "2 dishes")]
    [InlineData(1250, "1250 dishes")]
    public void Count_ShouldUseTheRightWord_WhenGivenACount(int count, string expected)
    {
        Plural.Count(count, "dish", "dishes").ShouldBe(expected);
    }

    [Theory]
    [InlineData(1, "order")]
    [InlineData(3, "orders")]
    public void Word_ShouldAddAnS_WhenNoPluralIsGiven(int count, string expected)
    {
        Plural.Word(count, "order").ShouldBe(expected);
    }
}
