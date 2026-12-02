using Admin.Web.Models.Entities;
using Admin.Web.Models.Identity;
using Admin.Web.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;
using Shared.Contracts.Seed;

namespace Admin.Web.Data;

public static class DemoSeeder
{
    public static async Task<bool> SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IServiceProvider provider = scope.ServiceProvider;
        AdminDbContext db = provider.GetRequiredService<AdminDbContext>();
        ILogger logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoSeeder).FullName!);

        if (await db.Categories.AnyAsync(ct) || await db.MenuItems.AnyAsync(ct) || await db.Orders.AnyAsync(ct))
        {
            logger.LogInformation("Demo data was not seeded because the database already has a menu or orders");
            return false;
        }

        string timeZone = provider.GetRequiredService<IOptions<RestaurantOptions>>().Value.TimeZone;
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        Guid? staffId = await StaffUserIdAsync(db, ct);

        AddMenu(db);
        db.Orders.AddRange(orders.Select(o => ToOrder(o, staffId)));
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded the demo data: {Dishes} dishes and {Orders} orders",
            DemoMenu.Dishes.Count, orders.Count);
        return true;
    }

    private static async Task<Guid?> StaffUserIdAsync(AdminDbContext db, CancellationToken ct)
    {
        string staffEmail = IdentitySeeder.DemoUsers.First(u => u.Role == AdminRoles.Staff).Email.ToUpperInvariant();

        return await db.Users
            .Where(u => u.NormalizedEmail == staffEmail)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);
    }

    private static void AddMenu(AdminDbContext db)
    {
        db.Categories.AddRange(DemoMenu.Categories.Select(c => new Category
        {
            Id = c.Id,
            Name = c.Name,
            SortOrder = c.SortOrder
        }));

        db.MenuItems.AddRange(DemoMenu.Dishes.Select(d => new MenuItem
        {
            Id = d.Id,
            CategoryId = d.CategoryId,
            Name = d.Name,
            Description = d.Description,
            Price = d.Price,
            PhotoUrl = d.PhotoFile,
            IsVegetarian = d.IsVegetarian,
            Extras = d.Extras.Select(e => new MenuItemExtra { Id = e.Id, MenuItemId = d.Id, Name = e.Name, Price = e.Price }).ToList()
        }));
    }

    private static Order ToOrder(DemoOrder demo, Guid? staffId) => new()
    {
        Id = demo.Id,
        OrderNumber = demo.OrderNumber,
        CustomerId = demo.Customer.Id,
        CustomerName = demo.Customer.FullName,
        CustomerPhone = demo.Customer.Phone,
        Address = demo.Address,
        Notes = demo.Notes,
        DeliveryType = demo.DeliveryType,
        PaymentMethod = demo.PaymentMethod,
        PaymentStatus = PaymentStatusOf(demo),
        Status = demo.Status,
        Total = demo.Total,
        EstimatedDeliveryTime = demo.EstimatedDeliveryTime,
        PlacedAt = demo.PlacedAt,
        Items = demo.Items.Select(i => new OrderItem
        {
            Id = i.Id,
            OrderId = demo.Id,
            MenuItemId = i.Dish.Id,
            Name = i.Dish.Name,
            UnitPrice = i.Dish.Price,
            Quantity = i.Quantity,
            Extras = i.Extras.Select(e => new OrderItemExtra { Id = e.Id, OrderItemId = i.Id, Name = e.Name, Price = e.Price }).ToList()
        }).ToList(),
        StatusHistory = demo.History.Select(h => new OrderStatusHistory
        {
            Id = h.Id,
            OrderId = demo.Id,
            Status = h.Status,
            ChangedAt = h.ChangedAt,
            ChangedByUserId = h.ByStaff ? staffId : null,
            Note = h.Note
        }).ToList(),
        Payment = demo.Payment is null
            ? null
            : new Payment
            {
                Id = demo.Payment.Id,
                OrderId = demo.Id,
                Amount = demo.Total,
                Method = PaymentMethod.Online,
                PaidAt = demo.Payment.PaidAt
            },
        Ratings = demo.Ratings.Select(r => new Rating
        {
            Id = r.Id,
            OrderId = demo.Id,
            MenuItemId = r.MenuItemId,
            CustomerName = demo.Customer.FullName,
            Stars = r.Stars,
            Comment = r.Comment,
            RatedAt = r.RatedAt
        }).ToList()
    };

    private static PaymentStatus PaymentStatusOf(DemoOrder demo) => demo switch
    {
        { Payment: not null } or { Status: OrderStatus.Delivered } => PaymentStatus.Paid,
        { PaymentMethod: PaymentMethod.Cash } => PaymentStatus.CashOnDelivery,
        _ => PaymentStatus.Unpaid
    };
}
