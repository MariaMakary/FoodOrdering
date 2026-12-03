using Client.Web.Models.ViewModels;
using Shared.Contracts.Enums;

namespace Client.Web.Services;

public sealed record OrderTimelineStep(OrderStatus Status, string State, bool IsCurrent, bool IsStopped, DateTime? ReachedAt);

public static class OrderTimeline
{
    public const string Done = "is-done";
    public const string Current = "is-current";
    public const string Pending = "is-pending";

    private static readonly OrderStatus[] PickupSteps =
        [OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Preparing, OrderStatus.Ready, OrderStatus.Delivered];

    private static readonly OrderStatus[] DeliverySteps =
        [OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Preparing, OrderStatus.Ready, OrderStatus.OutForDelivery, OrderStatus.Delivered];

    public static bool IsStopped(OrderStatus status) => status is OrderStatus.Rejected or OrderStatus.Cancelled;

    public static bool IsFinal(OrderStatus status) => IsStopped(status) || status == OrderStatus.Delivered;

    public static IReadOnlyList<OrderTimelineStep> Build(
        OrderStatus status,
        DeliveryType deliveryType,
        IReadOnlyList<OrderStatusHistoryViewModel> history)
    {
        IReadOnlyList<OrderStatus> steps = IsStopped(status)
            ? [OrderStatus.Placed, status]
            : deliveryType == DeliveryType.Pickup ? PickupSteps : DeliverySteps;
        int current = steps.ToList().IndexOf(status);

        return steps
            .Select((step, i) => new OrderTimelineStep(
                step,
                StateOf(i, current, status),
                i == current,
                IsStopped(step),
                history.LastOrDefault(h => h.Status == step)?.ChangedAt))
            .ToList();
    }

    private static string StateOf(int index, int current, OrderStatus status)
    {
        if (index < current || (index == current && status == OrderStatus.Delivered))
        {
            return Done;
        }

        return index == current ? Current : Pending;
    }
}
