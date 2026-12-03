using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Shared.Contracts.Enums;

namespace Client.Web.Models.Validation;

[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredIfDeliveryAttribute(string deliveryTypeProperty) : ValidationAttribute, IClientModelValidator
{
    public const string ClientRuleName = "requiredifdelivery";

    public string DeliveryTypeProperty { get; } = deliveryTypeProperty;

    public int MinimumLength { get; init; } = 1;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        object? deliveryType = validationContext.ObjectType.GetProperty(DeliveryTypeProperty)?.GetValue(validationContext.ObjectInstance);
        if (deliveryType is DeliveryType.Delivery && ((value as string)?.Trim().Length ?? 0) < MinimumLength)
        {
            string[] members = validationContext.MemberName is null ? [] : [validationContext.MemberName];
            return new ValidationResult(FormatErrorMessage(validationContext.DisplayName), members);
        }

        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd($"data-val-{ClientRuleName}", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
        context.Attributes.TryAdd($"data-val-{ClientRuleName}-other", DeliveryTypeProperty);
        context.Attributes.TryAdd($"data-val-{ClientRuleName}-value", DeliveryType.Delivery.ToString());
        context.Attributes.TryAdd($"data-val-{ClientRuleName}-min", MinimumLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
