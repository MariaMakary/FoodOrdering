using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Shared.Contracts.Enums;
using Shared.Contracts.Messages;

namespace Admin.Web.Services;

public class OrderService(IOrderRepository orders, IAdminNotifier notifier, ILogger<OrderService> logger) : IOrderService
{
    public async Task<OrderBoardViewModel> GetActiveOrdersAsync(CancellationToken ct = default)
    {
        List<Order> active = await orders.GetActiveAsync(OrderCards.ActiveStatuses, ct);

        return new OrderBoardViewModel
        {
            Columns = OrderCards.ActiveStatuses
                .Select(status => new OrderBoardColumnViewModel
                {
                    Status = status,
                    Title = OrderCards.TitleOf(status),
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
    }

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
