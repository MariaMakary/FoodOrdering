using Shared.Contracts.Formatting;
using Shouldly;

namespace FoodOrdering.UnitTests.Contracts;

public class MoneyTests
{
    [Theory]
    [InlineData("4.5", "$4.50")]
    [InlineData("0", "$0.00")]
    [InlineData("12345.5", "$12,345.50")]
    [InlineData("9.999", "$10.00")]
    public void Format_ShouldShowDollarsWithThousandsAndTwoDecimals_WhenGivenAnAmount(string amount, string expected)
    {
        Money.Format(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(expected);
    }
}
