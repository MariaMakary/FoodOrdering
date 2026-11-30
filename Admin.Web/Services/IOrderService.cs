using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;

namespace Admin.Web.Services;

public interface IOrderService
{
    Task CreateFromMessageAsync(OrderPlaced message, CancellationToken ct = default);
    Task<OrderBoardViewModel> GetActiveOrdersAsync(CancellationToken ct = default);
    Task<OrderHistoryViewModel> GetHistoryAsync(
        OrderStatus? status,
        DateOnly? from,
        DateOnly? to,
        string? search,
        int page,
        CancellationToken ct = default);
    Task<AdminOrderDetailsViewModel?> GetDetailsAsync(Guid orderId, CancellationToken ct = default);
    Task<ServiceResult> AcceptAsync(Guid orderId, int estimatedMinutes, Guid staffUserId, CancellationToken ct = default);
    Task<ServiceResult> RejectAsync(Guid orderId, string? reason, Guid staffUserId, CancellationToken ct = default);
    Task<ServiceResult> MoveToNextStatusAsync(Guid orderId, Guid staffUserId, CancellationToken ct = default);
}
