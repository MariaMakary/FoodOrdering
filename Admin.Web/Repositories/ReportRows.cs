using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public sealed record ReportOrderRow(Guid Id, DateTime PlacedAt, OrderStatus Status, PaymentStatus PaymentStatus, decimal Total);

public sealed record DishQuantityRow(string Name, int Quantity);

public sealed record StatusChangeRow(Guid OrderId, OrderStatus Status, DateTime ChangedAt);
