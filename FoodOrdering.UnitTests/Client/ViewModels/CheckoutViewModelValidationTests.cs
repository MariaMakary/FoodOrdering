using System.ComponentModel.DataAnnotations;
using Client.Web.Models.Validation;
using Client.Web.Models.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.ViewModels;

public class CheckoutViewModelValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldAskForTheAddress_WhenTheOrderIsDeliveredAndTheAddressIsEmpty(string? address)
    {
        List<ValidationResult> errors = Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Delivery, Address = address });

        ValidationResult error = errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe(CheckoutViewModel.AddressRequiredMessage);
        error.MemberNames.ShouldBe([nameof(CheckoutViewModel.Address)]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenTheOrderIsPickedUpWithoutAnAddress()
    {
        Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Pickup, Address = null }).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_ShouldPass_WhenTheOrderIsDeliveredWithAnAddress()
    {
        Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Delivery, Address = "Hamra Street 12, Beirut" }).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("a")]
    [InlineData(" Hamr ")]
    public void Validate_ShouldAskForTheFullAddress_WhenTheAddressIsTooShort(string address)
    {
        List<ValidationResult> errors = Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Delivery, Address = address });

        ValidationResult error = errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe(CheckoutViewModel.AddressRequiredMessage);
        error.MemberNames.ShouldBe([nameof(CheckoutViewModel.Address)]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenTheOrderIsPickedUpWithAShortLeftoverAddress()
    {
        Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Pickup, Address = "a" }).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_ShouldRefuseTheAddress_WhenItIsLongerThan500Characters()
    {
        List<ValidationResult> errors = Validate(new CheckoutViewModel { DeliveryType = DeliveryType.Delivery, Address = new string('a', 501) });

        errors.ShouldHaveSingleItem().MemberNames.ShouldBe([nameof(CheckoutViewModel.Address)]);
    }

    [Fact]
    public void AddValidation_ShouldWriteTheBrowserRule_WhenTheAddressFieldIsRendered()
    {
        var attribute = new RequiredIfDeliveryAttribute(nameof(CheckoutViewModel.DeliveryType))
        {
            ErrorMessage = CheckoutViewModel.AddressRequiredMessage
        };
        var provider = new EmptyModelMetadataProvider();
        var attributes = new Dictionary<string, string>();
        var context = new ClientModelValidationContext(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
            provider.GetMetadataForProperty(typeof(CheckoutViewModel), nameof(CheckoutViewModel.Address)),
            provider,
            attributes);

        attribute.AddValidation(context);

        attributes["data-val"].ShouldBe("true");
        attributes["data-val-requiredifdelivery"].ShouldBe(CheckoutViewModel.AddressRequiredMessage);
        attributes["data-val-requiredifdelivery-other"].ShouldBe(nameof(CheckoutViewModel.DeliveryType));
        attributes["data-val-requiredifdelivery-value"].ShouldBe(nameof(DeliveryType.Delivery));
        attributes["data-val-requiredifdelivery-min"].ShouldBe("1");
    }

    private static List<ValidationResult> Validate(CheckoutViewModel model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        return errors;
    }
}
