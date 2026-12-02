using Shared.Contracts.Enums;

namespace Shared.Contracts.Seed;

public sealed record DemoCategory(Guid Id, string Name, int SortOrder);

public sealed record DemoExtra(Guid Id, string Name, decimal Price);

public sealed record DemoDish(
    Guid Id,
    Guid CategoryId,
    string Name,
    string Description,
    decimal Price,
    string PhotoFile,
    bool IsVegetarian,
    IReadOnlyList<DemoExtra> Extras);

public sealed record DemoCustomer(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Phone,
    string Address)
{
    public string FullName => $"{FirstName} {LastName}";
}

public sealed record DemoOrderItemExtra(Guid Id, string Name, decimal Price);

public sealed record DemoOrderItem(Guid Id, DemoDish Dish, int Quantity, IReadOnlyList<DemoOrderItemExtra> Extras)
{
    public decimal LineTotal => (Dish.Price + Extras.Sum(e => e.Price)) * Quantity;
}

public sealed record DemoStatusChange(Guid Id, OrderStatus Status, DateTime ChangedAt, string? Note, bool ByStaff);

public sealed record DemoPayment(Guid Id, string SessionId, DateTime PaidAt);

public sealed record DemoRating(Guid Id, Guid MenuItemId, int Stars, string? Comment, DateTime RatedAt);

public sealed record DemoOrder(
    Guid Id,
    string OrderNumber,
    DemoCustomer Customer,
    DeliveryType DeliveryType,
    string? Address,
    string? Notes,
    PaymentMethod PaymentMethod,
    OrderStatus Status,
    DateTime? EstimatedDeliveryTime,
    string? RejectionReason,
    DemoPayment? Payment,
    IReadOnlyList<DemoOrderItem> Items,
    IReadOnlyList<DemoStatusChange> History,
    IReadOnlyList<DemoRating> Ratings)
{
    public DateTime PlacedAt => History[0].ChangedAt;

    public DateTime LastStatusChangedAt => History[^1].ChangedAt;

    public decimal Total => Items.Sum(i => i.LineTotal);
}
