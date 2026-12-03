using Client.Web.Models.Entities;
using Client.Web.Models.Enums;
using Client.Web.Models.Identity;
using Client.Web.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;
using Shared.Contracts.Seed;

namespace Client.Web.Data;

public static class DemoSeeder
{
    public static async Task<bool> SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IServiceProvider provider = scope.ServiceProvider;
        SeedOptions options = provider.GetRequiredService<IOptions<SeedOptions>>().Value;
        ClientDbContext db = provider.GetRequiredService<ClientDbContext>();
        ILogger logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoSeeder).FullName!);

        if (await HasDataAsync(db, ct))
        {
            logger.LogInformation("Demo data was not seeded because the database already has a menu, orders or demo customers");
            return false;
        }

        string password = Required(options.DemoPassword, nameof(SeedOptions.DemoPassword));
        string photoBaseUrl = Required(options.MenuPhotoBaseUrl, nameof(SeedOptions.MenuPhotoBaseUrl)).TrimEnd('/');
        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(provider.GetRequiredService<IOptions<RestaurantOptions>>().Value.TimeZone);
        DateTime utcNow = DateTime.UtcNow;
        IReadOnlyList<DemoOrder> orders = DemoOrders.Generate(utcNow, zone);

        Guid customerRoleId = await db.Roles
            .Where(r => r.NormalizedName == ClientRoles.Customer.ToUpperInvariant())
            .Select(r => r.Id)
            .SingleOrDefaultAsync(ct);
        if (customerRoleId == Guid.Empty)
        {
            throw new InvalidOperationException($"The {ClientRoles.Customer} role must exist before the demo data is seeded.");
        }

        AddCustomers(db, provider.GetRequiredService<IPasswordHasher<ApplicationUser>>(), password, customerRoleId);
        AddMenu(db, photoBaseUrl, utcNow);
        db.Orders.AddRange(orders.Select(ToOrder));
        db.Ratings.AddRange(orders.SelectMany(o => o.Ratings.Select(r => ToRating(o, r))));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await MoveDatesBackAsync(db, ct);
        await AdvanceOrderNumbersAsync(db, orders, ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Seeded the demo data: {Dishes} dishes, {Customers} customers and {Orders} orders",
            DemoMenu.Dishes.Count, DemoMenu.Customers.Count, orders.Count);
        return true;
    }

    private static async Task<bool> HasDataAsync(ClientDbContext db, CancellationToken ct)
    {
        string[] demoEmails = DemoMenu.Customers.Select(c => c.Email.ToUpperInvariant()).ToArray();

        return await db.Categories.AnyAsync(ct)
            || await db.MenuItems.AnyAsync(ct)
            || await db.Orders.AnyAsync(ct)
            || await db.Users.AnyAsync(u => demoEmails.Contains(u.NormalizedEmail!), ct);
    }

    private static void AddCustomers(ClientDbContext db, IPasswordHasher<ApplicationUser> hasher, string password, Guid customerRoleId)
    {
        foreach (DemoCustomer customer in DemoMenu.Customers)
        {
            var user = new ApplicationUser
            {
                Id = customer.Id,
                UserName = customer.Email,
                NormalizedUserName = customer.Email.ToUpperInvariant(),
                Email = customer.Email,
                NormalizedEmail = customer.Email.ToUpperInvariant(),
                EmailConfirmed = true,
                PhoneNumber = customer.Phone,
                FirstName = customer.FirstName,
                LastName = customer.LastName,
                DefaultAddress = customer.Address,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                LockoutEnabled = true
            };
            user.PasswordHash = hasher.HashPassword(user, password);

            db.Users.Add(user);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = customerRoleId });
        }
    }

    private static void AddMenu(ClientDbContext db, string photoBaseUrl, DateTime utcNow)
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
            PhotoUrl = photoBaseUrl + d.PhotoFile,
            IsVegetarian = d.IsVegetarian,
            SourceUpdatedAt = utcNow,
            Extras = d.Extras.Select(e => new MenuItemExtra { Id = e.Id, MenuItemId = d.Id, Name = e.Name, Price = e.Price }).ToList()
        }));
    }

    private static Order ToOrder(DemoOrder demo) => new()
    {
        Id = demo.Id,
        OrderNumber = demo.OrderNumber,
        CustomerId = demo.Customer.Id,
        DeliveryType = demo.DeliveryType,
        Address = demo.Address,
        Notes = demo.Notes,
        PaymentMethod = demo.PaymentMethod,
        PaymentStatus = PaymentStatusOf(demo),
        Status = demo.Status,
        Total = demo.Total,
        EstimatedDeliveryTime = demo.EstimatedDeliveryTime,
        RejectionReason = demo.RejectionReason,
        LastStatusChangedAt = demo.LastStatusChangedAt,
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
            Note = h.Note
        }).ToList(),
        Payment = demo.Payment is null
            ? null
            : new Payment
            {
                Id = demo.Payment.Id,
                OrderId = demo.Id,
                ProviderSessionId = demo.Payment.SessionId,
                Amount = demo.Total,
                Method = PaymentMethod.Online,
                Status = PaymentAttemptStatus.Succeeded,
                PaidAt = demo.Payment.PaidAt
            }
    };

    private static PaymentStatus PaymentStatusOf(DemoOrder demo) => demo switch
    {
        { Payment: not null } => PaymentStatus.Paid,
        { PaymentMethod: PaymentMethod.Cash } => PaymentStatus.CashOnDelivery,
        _ => PaymentStatus.Unpaid
    };

    private static Rating ToRating(DemoOrder order, DemoRating rating) => new()
    {
        Id = rating.Id,
        OrderId = order.Id,
        MenuItemId = rating.MenuItemId,
        CustomerId = order.Customer.Id,
        Stars = rating.Stars,
        Comment = rating.Comment
    };

    private static async Task MoveDatesBackAsync(ClientDbContext db, CancellationToken ct)
    {
        await db.Orders.ExecuteUpdateAsync(s => s
            .SetProperty(o => o.CreatedAt, o => o.StatusHistory.Min(h => h.ChangedAt))
            .SetProperty(o => o.UpdatedAt, o => o.LastStatusChangedAt), ct);

        IQueryable<Order> orders = db.Orders;
        await db.Ratings.ExecuteUpdateAsync(s => s
            .SetProperty(r => r.CreatedAt, r => orders.Where(o => o.Id == r.OrderId).Max(o => o.LastStatusChangedAt) + DemoOrders.RatingDelay)
            .SetProperty(r => r.UpdatedAt, r => orders.Where(o => o.Id == r.OrderId).Max(o => o.LastStatusChangedAt) + DemoOrders.RatingDelay), ct);
    }

    private static async Task AdvanceOrderNumbersAsync(ClientDbContext db, IReadOnlyList<DemoOrder> orders, CancellationToken ct)
    {
        string sequence = $"\"{ClientDbContext.OrderNumberSequence}\"";
        long lastNumber = DemoOrders.FirstOrderNumber + orders.Count - 1;
        await db.Database.ExecuteSqlAsync($"SELECT setval(CAST({sequence} AS regclass), {lastNumber})", ct);
    }

    private static string Required(string value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{SeedOptions.SectionName}:{name} is missing. Set it in appsettings.json or appsettings.Development.json.")
            : value;
}
