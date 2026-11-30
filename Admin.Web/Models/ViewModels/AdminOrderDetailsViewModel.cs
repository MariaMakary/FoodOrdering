using Shared.Contracts.Enums;

namespace Admin.Web.Models.ViewModels;

public class AdminOrderDetailsViewModel
{
    public Guid Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public OrderStatus Status { get; init; }
    public DeliveryType DeliveryType { get; init; }
    public DateTime PlacedAt { get; init; }
    public DateTime? EstimatedDeliveryTime { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string? Address { get; init; }
    public string? Notes { get; init; }
    public PaymentMethod PaymentMethod { get; init; }
    public PaymentStatus PaymentStatus { get; init; }
    public decimal? PaidAmount { get; init; }
    public DateTime? PaidAt { get; init; }
    public decimal Total { get; init; }
    public IReadOnlyList<AdminOrderItemViewModel> Items { get; init; } = [];
    public IReadOnlyList<AdminOrderStatusChangeViewModel> StatusHistory { get; init; } = [];
}

public class AdminOrderItemViewModel
{
    public string Name { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal LineTotal { get; init; }
    public IReadOnlyList<AdminOrderItemExtraViewModel> Extras { get; init; } = [];
}

public record AdminOrderItemExtraViewModel(string Name, decimal Price);

public class AdminOrderStatusChangeViewModel
{
    public OrderStatus Status { get; init; }
    public DateTime ChangedAt { get; init; }
    public string ChangedBy { get; init; } = string.Empty;
    public string? Note { get; init; }
}
