using Shared.Contracts.Enums;

namespace Admin.Web.Repositories;

public sealed record OrderHistoryFilter(OrderStatus? Status, DateTime? PlacedFromUtc, DateTime? PlacedBeforeUtc, string? Search);
