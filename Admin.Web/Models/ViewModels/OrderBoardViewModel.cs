using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class OrderBoardViewModel
{
    public IReadOnlyList<OrderBoardColumnViewModel> Columns { get; init; } = [];

    public int WaitingCount => CountOf(OrderStatus.Placed);

    public int InKitchenCount => CountOf(OrderStatus.Accepted, OrderStatus.Preparing);

    public int OutCount => CountOf(OrderStatus.OutForDelivery);

    private int CountOf(params OrderStatus[] statuses) =>
        Columns.Where(c => statuses.Contains(c.Status)).Sum(c => c.Orders.Count);
}

public class OrderBoardColumnViewModel
{
    public OrderStatus Status { get; init; }
    public string Title { get; init; } = string.Empty;
    public string EmptyText { get; init; } = string.Empty;
    public int LateAfterMinutes { get; init; }
    public IReadOnlyList<OrderCardViewModel> Orders { get; init; } = [];
}

public class OrderCardViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime PlacedAt { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string ItemsSummary { get; init; } = string.Empty;
    public IReadOnlyList<OrderCardItemViewModel> Items { get; init; } = [];
    public decimal Total { get; init; }
    public bool IsPaid { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public bool IsAwaitingPayment { get; init; }
    public DeliveryType DeliveryType { get; init; }
    public OrderStatus Status { get; init; }
}

public class OrderCardItemViewModel
{
    public int Quantity { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Extras { get; init; } = string.Empty;
}
