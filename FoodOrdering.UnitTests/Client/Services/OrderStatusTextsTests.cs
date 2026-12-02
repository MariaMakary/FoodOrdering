using System.Text.Json;
using Client.Web.Services;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class OrderStatusTextsTests
{
    public static TheoryData<OrderStatus, DeliveryType> EveryStatusAndDeliveryType()
    {
        TheoryData<OrderStatus, DeliveryType> data = [];
        foreach (OrderStatus status in Enum.GetValues<OrderStatus>())
        {
            foreach (DeliveryType deliveryType in Enum.GetValues<DeliveryType>())
            {
                data.Add(status, deliveryType);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndDeliveryType))]
    public void HeadlineOf_ShouldHaveATextForEveryStatus(OrderStatus status, DeliveryType deliveryType)
    {
        OrderStatusTexts.HeadlineOf(status, deliveryType).ShouldNotBeNullOrWhiteSpace();
        OrderStatusTexts.BadgeOf(status).ShouldNotBeNullOrWhiteSpace();
        OrderStatusTexts.StepNameOf(status, deliveryType).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void BadgeOf_ShouldSpellOutOutForDelivery()
    {
        OrderStatusTexts.BadgeOf(OrderStatus.OutForDelivery).ShouldBe("Out for delivery");
        OrderStatusTexts.BadgeOf(OrderStatus.Preparing).ShouldBe("Preparing");
    }

    [Theory]
    [InlineData(OrderStatus.Ready, "Ready to collect", "Ready, waiting for the driver")]
    [InlineData(OrderStatus.Delivered, "Collected", "Delivered")]
    public void HeadlineOf_ShouldDifferForPickupAndDelivery_WhenTheStepDependsOnIt(OrderStatus status, string pickup, string delivery)
    {
        OrderStatusTexts.HeadlineOf(status, DeliveryType.Pickup).ShouldBe(pickup);
        OrderStatusTexts.HeadlineOf(status, DeliveryType.Delivery).ShouldBe(delivery);
    }

    [Fact]
    public void StepNameOf_ShouldSayCollected_WhenAPickupOrderIsDelivered()
    {
        OrderStatusTexts.StepNameOf(OrderStatus.Delivered, DeliveryType.Pickup).ShouldBe("Collected");
        OrderStatusTexts.StepNameOf(OrderStatus.Delivered, DeliveryType.Delivery).ShouldBe("Delivered");
    }

    [Theory]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Accepted)]
    public void DetailsHintOf_ShouldBeEmptyOnlyForRejected(OrderStatus status)
    {
        string hint = OrderStatusTexts.DetailsHintOf(status, DeliveryType.Delivery);

        (hint.Length == 0).ShouldBe(status == OrderStatus.Rejected);
    }

    [Fact]
    public void ConfirmationHintOf_ShouldSayThePageUpdates_OnlyWhileTheOrderIsPlaced()
    {
        OrderStatusTexts.ConfirmationHintOf(OrderStatus.Placed).ShouldBe(OrderStatusTexts.UpdatesLiveHint);
        OrderStatusTexts.ConfirmationHintOf(OrderStatus.Accepted).ShouldBe(OrderStatusTexts.FollowOrderHint);
    }

    [Fact]
    public void ScriptJson_ShouldHoldTheSameTextsAsTheViews_ForEveryStatusAndDeliveryType()
    {
        using JsonDocument json = JsonDocument.Parse(OrderStatusTexts.ScriptJson());

        foreach (DeliveryType deliveryType in Enum.GetValues<DeliveryType>())
        {
            foreach (OrderStatus status in Enum.GetValues<OrderStatus>())
            {
                JsonElement texts = json.RootElement.GetProperty(deliveryType.ToString()).GetProperty(status.ToString());
                texts.GetProperty("badge").GetString().ShouldBe(OrderStatusTexts.BadgeOf(status));
                texts.GetProperty("headline").GetString().ShouldBe(OrderStatusTexts.HeadlineOf(status, deliveryType));
                texts.GetProperty("detailsHint").GetString().ShouldBe(OrderStatusTexts.DetailsHintOf(status, deliveryType));
                texts.GetProperty("confirmationHint").GetString().ShouldBe(OrderStatusTexts.ConfirmationHintOf(status));
            }
        }
    }
}
