using System.ComponentModel.DataAnnotations;
using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class MenuItemFormViewModelValidationTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10000.01")]
    public void Validate_ShouldRefuseThePrice_WhenItIsNotBetweenOneCentAndTenThousand(string price)
    {
        List<ValidationResult> errors = Validate(ValidForm(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));

        ValidationResult error = errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe(MenuItemFormViewModel.PriceMessage);
        error.MemberNames.ShouldBe([nameof(MenuItemFormViewModel.Price)]);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("9.50")]
    [InlineData("10000")]
    public void Validate_ShouldAcceptThePrice_WhenItIsBetweenOneCentAndTenThousand(string price)
    {
        Validate(ValidForm(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture))).ShouldBeEmpty();
    }

    private static MenuItemFormViewModel ValidForm(decimal price) => new()
    {
        Name = "Margherita",
        Price = price,
        CategoryId = Guid.NewGuid()
    };

    private static List<ValidationResult> Validate(MenuItemFormViewModel model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        return errors;
    }
}
