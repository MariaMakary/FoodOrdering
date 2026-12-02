using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;

namespace Admin.Web.Services;

public static class OrderDetailsMapping
{
    public const string CustomerName = "Customer";
    public const string DeletedUserName = "Deleted user";

    public static OrderHistoryRowViewModel ToRow(Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        CustomerName = order.CustomerName,
        PlacedAt = order.PlacedAt,
        Total = order.Total,
        IsPaid = order.PaymentStatus == PaymentStatus.Paid,
        PaymentMethod = order.PaymentMethod,
        Status = order.Status
    };

    public static AdminOrderDetailsViewModel ToDetails(Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        Status = order.Status,
        DeliveryType = order.DeliveryType,
        PlacedAt = order.PlacedAt,
        EstimatedDeliveryTime = order.EstimatedDeliveryTime,
        CustomerName = order.CustomerName,
        CustomerPhone = order.CustomerPhone,
        Address = order.Address,
        Notes = order.Notes,
        PaymentMethod = order.PaymentMethod,
        PaymentStatus = order.PaymentStatus,
        PaidAmount = order.Payment?.Amount,
        PaidAt = order.Payment?.PaidAt,
        Total = order.Total,
        Items = order.Items
            .OrderBy(i => i.Name)
            .Select(i => new AdminOrderItemViewModel
            {
                Name = i.Name,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = (i.UnitPrice + i.Extras.Sum(e => e.Price)) * i.Quantity,
                Extras = i.Extras.OrderBy(e => e.Name).Select(e => new AdminOrderItemExtraViewModel(e.Name, e.Price)).ToList()
            })
            .ToList(),
        StatusHistory = order.StatusHistory
            .OrderBy(h => h.ChangedAt)
            .Select(h => new AdminOrderStatusChangeViewModel
            {
                Status = h.Status,
                ChangedAt = h.ChangedAt,
                ChangedBy = ChangedBy(h),
                Note = h.Note
            })
            .ToList()
    };

    private static string ChangedBy(OrderStatusHistory change)
    {
        if (change.ChangedByUser is not null)
        {
            string fullName = $"{change.ChangedByUser.FirstName} {change.ChangedByUser.LastName}".Trim();
            return fullName.Length > 0 ? fullName : change.ChangedByUser.Email ?? DeletedUserName;
        }

        return change.Status is OrderStatus.Placed or OrderStatus.Cancelled ? CustomerName : DeletedUserName;
    }
}
