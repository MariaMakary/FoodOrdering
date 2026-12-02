using System.Text.Json;
using Shared.Contracts.Enums;

namespace Client.Web.Services;

public static class OrderStatusTexts
{
    public const string UpdatesLiveHint = "This page updates by itself the moment they accept it.";
    public const string FollowOrderHint = "Open the order to follow every step.";

    private static readonly JsonSerializerOptions ScriptJsonOptions = new(JsonSerializerDefaults.Web);

    public static string BadgeOf(OrderStatus status) => status switch
    {
        OrderStatus.OutForDelivery => "Out for delivery",
        _ => status.ToString()
    };

    public static string HeadlineOf(OrderStatus status, DeliveryType deliveryType) => status switch
    {
        OrderStatus.Placed => "Waiting for the restaurant",
        OrderStatus.Accepted => "Accepted",
        OrderStatus.Preparing => "Being prepared",
        OrderStatus.Ready => IsPickup(deliveryType) ? "Ready to collect" : "Ready, waiting for the driver",
        OrderStatus.OutForDelivery => "On the way",
        OrderStatus.Delivered => IsPickup(deliveryType) ? "Collected" : "Delivered",
        OrderStatus.Rejected => "The restaurant couldn't take this order",
        OrderStatus.Cancelled => "Cancelled",
        _ => status.ToString()
    };

    public static string DetailsHintOf(OrderStatus status, DeliveryType deliveryType) => status switch
    {
        OrderStatus.Placed => "You can still cancel it until the restaurant accepts it.",
        OrderStatus.Accepted or OrderStatus.Preparing => "The kitchen is on it.",
        OrderStatus.Ready => IsPickup(deliveryType) ? "Come to the counter to pick it up." : "A driver will pick it up soon.",
        OrderStatus.OutForDelivery => "Your food is on its way to you.",
        OrderStatus.Delivered => "Enjoy your meal!",
        OrderStatus.Cancelled => "You cancelled this order.",
        _ => string.Empty
    };

    public static string ConfirmationHintOf(OrderStatus status) =>
        status == OrderStatus.Placed ? UpdatesLiveHint : FollowOrderHint;

    public static string StepNameOf(OrderStatus status, DeliveryType deliveryType) => status switch
    {
        OrderStatus.OutForDelivery => "Out for delivery",
        OrderStatus.Delivered => IsPickup(deliveryType) ? "Collected" : "Delivered",
        _ => status.ToString()
    };

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, OrderStatusTextSet>> ForScript() =>
        Enum.GetValues<DeliveryType>().ToDictionary(
            deliveryType => deliveryType.ToString(),
            deliveryType => (IReadOnlyDictionary<string, OrderStatusTextSet>)Enum.GetValues<OrderStatus>().ToDictionary(
                status => status.ToString(),
                status => new OrderStatusTextSet(
                    BadgeOf(status),
                    HeadlineOf(status, deliveryType),
                    DetailsHintOf(status, deliveryType),
                    ConfirmationHintOf(status))));

    public static string ScriptJson() => JsonSerializer.Serialize(ForScript(), ScriptJsonOptions);

    private static bool IsPickup(DeliveryType deliveryType) => deliveryType == DeliveryType.Pickup;
}

public record OrderStatusTextSet(string Badge, string Headline, string DetailsHint, string ConfirmationHint);
