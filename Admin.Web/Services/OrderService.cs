using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Shared.Contracts.Enums;
using Shared.Contracts.Formatting;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;

namespace Admin.Web.Services;

public class OrderService(
    IOrderRepository orders,
    IOutbox outbox,
    IAdminNotifier notifier,
    RestaurantTime clock,
    ILogger<OrderService> logger) : IOrderService
{
    public async Task<OrderHistoryViewModel> GetHistoryAsync(
        OrderStatus? status,
        DateOnly? from,
        DateOnly? to,
        string? search,
        int page,
        CancellationToken ct = default)
    {
        string? cleanSearch = CleanSearch(search);
        var filter = new OrderHistoryFilter(
            status,
            from is DateOnly first ? RestaurantDay.StartOfDayUtc(first, clock.Zone) : null,
            to is DateOnly last ? RestaurantDay.StartOfDayUtc(last.AddDays(1), clock.Zone) : null,
            cleanSearch);

        int totalCount = await orders.CountHistoryAsync(filter, ct);
        int totalPages = (int)Math.Ceiling(totalCount / (double)OrderHistoryViewModel.PageSize);
        int currentPage = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        List<Order> rows = totalCount == 0
            ? []
            : await orders.GetHistoryPageAsync(
                filter,
                (currentPage - 1) * OrderHistoryViewModel.PageSize,
                OrderHistoryViewModel.PageSize,
                ct);

        return new OrderHistoryViewModel
        {
            Status = status,
            From = from,
            To = to,
            Search = cleanSearch,
            Page = currentPage,
            TotalPages = totalPages,
            TotalCount = totalCount,
            Rows = rows.Select(OrderDetailsMapping.ToRow).ToList()
        };
    }

    public async Task<AdminOrderDetailsViewModel?> GetDetailsAsync(Guid orderId, CancellationToken ct = default)
    {
        Order? order = await orders.GetDetailsAsync(orderId, ct);
        return order is null ? null : OrderDetailsMapping.ToDetails(order);
    }

    public async Task<ServiceResult> AcceptAsync(Guid orderId, int estimatedMinutes, Guid staffUserId, CancellationToken ct = default)
    {
        if (estimatedMinutes is < OrderErrors.MinEstimatedMinutes or > OrderErrors.MaxEstimatedMinutes)
        {
            return ServiceResult.Failure(OrderErrors.InvalidEstimate);
        }

        Order? order = await orders.GetOrderAsync(orderId, ct);
        ServiceError? error = CheckCanBeDecided(order);
        if (error is not null)
        {
            return ServiceResult.Failure(error);
        }

        if (OrderStatusRules.IsAwaitingOnlinePayment(order!.PaymentMethod, order.PaymentStatus))
        {
            return ServiceResult.Failure(OrderErrors.AwaitingOnlinePayment);
        }

        order.EstimatedDeliveryTime = DateTime.UtcNow.AddMinutes(estimatedMinutes);
        return await ChangeStatusAsync(order, OrderStatus.Accepted, staffUserId, note: null, ct);
    }

    public async Task<ServiceResult> RejectAsync(Guid orderId, string? reason, Guid staffUserId, CancellationToken ct = default)
    {
        string? trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > OrderErrors.MaxReasonLength)
        {
            return ServiceResult.Failure(OrderErrors.ReasonRequired);
        }

        Order? order = await orders.GetOrderAsync(orderId, ct);
        ServiceError? error = CheckCanBeDecided(order);
        if (error is not null)
        {
            return ServiceResult.Failure(error);
        }

        return await ChangeStatusAsync(order!, OrderStatus.Rejected, staffUserId, trimmed, ct);
    }

    public async Task<ServiceResult> MoveToNextStatusAsync(Guid orderId, Guid staffUserId, CancellationToken ct = default)
    {
        Order? order = await orders.GetOrderAsync(orderId, ct);
        ServiceError? error = CheckStillOpen(order);
        if (error is not null)
        {
            return ServiceResult.Failure(error);
        }

        OrderStatus? next = OrderStatusRules.GetNextStatus(order!.Status, order.DeliveryType);
        if (next is null)
        {
            return ServiceResult.Failure(OrderErrors.NoNextStatus);
        }

        return await ChangeStatusAsync(order, next.Value, staffUserId, note: null, ct);
    }

    public async Task<OrderBoardViewModel> GetActiveOrdersAsync(CancellationToken ct = default)
    {
        List<Order> active = await orders.GetActiveAsync(OrderCards.ActiveStatuses, ct);

        return new OrderBoardViewModel
        {
            Columns = OrderCards.ActiveStatuses
                .Select(status => new OrderBoardColumnViewModel
                {
                    Status = status,
                    Title = OrderCards.BoardTitleOf(status),
                    EmptyText = OrderCards.EmptyTextOf(status),
                    LateAfterMinutes = OrderCards.LateAfterMinutesOf(status),
                    Orders = active.Where(o => o.Status == status).Select(OrderCards.From).ToList()
                })
                .ToList()
        };
    }

    public async Task CreateFromMessageAsync(OrderPlaced message, CancellationToken ct = default)
    {
        if (await orders.ExistsAsync(message.OrderId, ct))
        {
            logger.LogWarning("Order {OrderId} ({OrderNumber}) already exists, ignoring the OrderPlaced message",
                message.OrderId, message.OrderNumber);
            return;
        }

        Order order = ToOrder(message);
        orders.Add(order);
        await orders.SaveChangesAsync(ct);

        logger.LogInformation("Order {OrderId} ({OrderNumber}) received with {ItemCount} items",
            message.OrderId, message.OrderNumber, message.Items.Count);

        try
        {
            await notifier.NewOrderAsync(OrderCards.From(order), ct);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Order {OrderId} was saved but the NewOrder live update to staff could not be sent", order.Id);
        }

        await NotifyPendingCountAsync(order.Id, ct);
    }

    private async Task<ServiceResult> ChangeStatusAsync(
        Order order,
        OrderStatus next,
        Guid staffUserId,
        string? note,
        CancellationToken ct)
    {
        OrderStatus previous = order.Status;
        if (!OrderStatusRules.CanChange(previous, next, order.DeliveryType))
        {
            logger.LogWarning("Refused changing order {OrderId} from {PreviousStatus} to {NewStatus}", order.Id, previous, next);
            return ServiceResult.Failure(OrderErrors.AlreadyFinal);
        }

        DateTime changedAt = DateTime.UtcNow;
        order.Status = next;
        if (next == OrderStatus.Delivered && order.PaymentStatus == PaymentStatus.CashOnDelivery)
        {
            order.PaymentStatus = PaymentStatus.Paid;
        }

        orders.AddHistory(new OrderStatusHistory
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Status = next,
            ChangedAt = changedAt,
            ChangedByUserId = staffUserId,
            Note = note
        });
        outbox.Add(new OrderStatusChanged
        {
            CorrelationId = order.Id,
            OrderId = order.Id,
            NewStatus = next,
            EstimatedDeliveryTime = order.EstimatedDeliveryTime,
            Reason = next == OrderStatus.Rejected ? note : null,
            ChangedAt = changedAt
        });

        if (!await orders.TrySaveChangesAsync(ct))
        {
            logger.LogWarning("Order {OrderId} was changed by someone else while staff {StaffUserId} moved it to {NewStatus}",
                order.Id, staffUserId, next);
            return ServiceResult.Failure(OrderErrors.ChangedBySomeoneElse);
        }

        logger.LogInformation("Order {OrderId} changed from {PreviousStatus} to {NewStatus} by staff {StaffUserId}",
            order.Id, previous, next, staffUserId);

        try
        {
            await notifier.OrderUpdatedAsync(order.Id, order.Status, order.PaymentStatus == PaymentStatus.Paid, ct);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Order {OrderId} was saved as {NewStatus} but the OrderUpdated live update to staff could not be sent",
                order.Id, next);
        }

        if (previous == OrderStatus.Placed)
        {
            await NotifyPendingCountAsync(order.Id, ct);
        }

        return ServiceResult.Success();
    }

    private async Task NotifyPendingCountAsync(Guid orderId, CancellationToken ct)
    {
        try
        {
            await notifier.PendingCountChangedAsync(await orders.CountPendingAsync(ct), ct);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Order {OrderId} was saved but the PendingCountChanged live update to staff could not be sent", orderId);
        }
    }

    private static string? CleanSearch(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        string trimmed = search.Trim();
        return trimmed.Length <= OrderHistoryViewModel.SearchMaxLength
            ? trimmed
            : trimmed[..OrderHistoryViewModel.SearchMaxLength];
    }

    private static ServiceError? CheckStillOpen(Order? order)
    {
        if (order is null)
        {
            return OrderErrors.OrderNotFound;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return OrderErrors.CancelledByCustomer;
        }

        return OrderStatusRules.IsFinal(order.Status) ? OrderErrors.AlreadyFinal : null;
    }

    private static ServiceError? CheckCanBeDecided(Order? order) =>
        CheckStillOpen(order) ?? (order!.Status == OrderStatus.Placed ? null : OrderErrors.NotPlaced);

    private static Order ToOrder(OrderPlaced message) => new()
    {
        Id = message.OrderId,
        OrderNumber = message.OrderNumber,
        CustomerId = message.CustomerId,
        CustomerName = message.CustomerName,
        CustomerPhone = message.CustomerPhone,
        Address = message.Address,
        Notes = message.Notes,
        DeliveryType = message.DeliveryType,
        PaymentMethod = message.PaymentMethod,
        PaymentStatus = message.PaymentMethod == PaymentMethod.Cash ? PaymentStatus.CashOnDelivery : PaymentStatus.Unpaid,
        Status = OrderStatus.Placed,
        Total = message.Total,
        PlacedAt = message.PlacedAt,
        Items = message.Items.Select(ToOrderItem).ToList(),
        StatusHistory =
        [
            new OrderStatusHistory
            {
                Id = Guid.NewGuid(),
                Status = OrderStatus.Placed,
                ChangedAt = message.PlacedAt
            }
        ]
    };

    private static OrderItem ToOrderItem(OrderItemDto item) => new()
    {
        Id = Guid.NewGuid(),
        MenuItemId = item.MenuItemId,
        Name = item.Name,
        UnitPrice = item.UnitPrice,
        Quantity = item.Quantity,
        Extras = item.Extras.Select(extra => new OrderItemExtra
        {
            Id = Guid.NewGuid(),
            Name = extra.Name,
            Price = extra.Price
        }).ToList()
    };
}
