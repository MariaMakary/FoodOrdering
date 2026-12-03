using System.ComponentModel.DataAnnotations;
using Client.Web.Models.Validation;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Shared.Contracts.Enums;

namespace Client.Web.Models.ViewModels;

public class CheckoutViewModel
{
    public const string AddressRequiredMessage = "Enter the full delivery address (street, building and area), or choose pickup.";
    public const int AddressMinLength = 5;

    [EnumDataType(typeof(DeliveryType))]
    [Display(Name = "Delivery or pickup")]
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Delivery;

    [RequiredIfDelivery(nameof(DeliveryType), ErrorMessage = AddressRequiredMessage, MinimumLength = AddressMinLength)]
    [StringLength(500)]
    [Display(Name = "Delivery address")]
    public string? Address { get; set; }

    [StringLength(1000)]
    [Display(Name = "Notes for the restaurant")]
    public string? Notes { get; set; }

    [EnumDataType(typeof(PaymentMethod))]
    [Display(Name = "Payment method")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Online;

    [BindNever]
    [ValidateNever]
    public CartViewModel Cart { get; set; } = new();
}
