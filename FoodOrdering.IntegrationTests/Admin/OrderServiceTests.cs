using Admin.Web.Data;
using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Contracts.Enums;
using Shared.Contracts.Formatting;
using Shared.Contracts.Messages;
using Shared.Persistence.Outbox;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class OrderServiceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AcceptAsync_ShouldSaveTheStatusTheStaffHistoryRowAndOneOutboxMessageTogether()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid staffId;
        Guid orderId;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            var staff = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = "staff@demo.com",
                NormalizedUserName = "STAFF@DEMO.COM",
                Email = "staff@demo.com",
                NormalizedEmail = "STAFF@DEMO.COM",
                FirstName = "Staff",
                LastName = "Demo"
            };
            seed.Users.Add(staff);
            await seed.SaveChangesAsync();
            staffId = staff.Id;
            Order order = await AdminOrderSeed.AddOrderAsync(seed, OrderStatus.Placed);
            orderId = order.Id;
            await seed.Orders.Where(o => o.Id == orderId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentStatus, PaymentStatus.Paid));
        }

        ServiceResult result;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            var service = new OrderService(
                new OrderRepository(context),
                new EfOutbox<AdminDbContext>(context),
                Substitute.For<IAdminNotifier>(),
                RestaurantTime.FromId("UTC"),
                NullLogger<OrderService>.Instance);
            result = await service.AcceptAsync(orderId, 25, staffId);
        }

        result.Succeeded.ShouldBeTrue();
        await using AdminDbContext check = postgres.NewDbContext<AdminDbContext>(connectionString);
        Order saved = await check.Orders.Include(o => o.StatusHistory).SingleAsync(o => o.Id == orderId);
        saved.Status.ShouldBe(OrderStatus.Accepted);
        saved.EstimatedDeliveryTime.ShouldNotBeNull();
        OrderStatusHistory accepted = saved.StatusHistory.Single(h => h.Status == OrderStatus.Accepted);
        accepted.ChangedByUserId.ShouldBe(staffId);
        OutboxMessage row = (await check.Set<OutboxMessage>().ToListAsync()).ShouldHaveSingleItem();
        OrderStatusChanged message = row.ToMessage().ShouldBeOfType<OrderStatusChanged>();
        message.OrderId.ShouldBe(orderId);
        message.NewStatus.ShouldBe(OrderStatus.Accepted);
        message.EstimatedDeliveryTime.ShouldNotBeNull().ShouldBe(saved.EstimatedDeliveryTime.Value, TimeSpan.FromMilliseconds(1));
        row.CorrelationId.ShouldBe(orderId);
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldApplyTheStatusDateAndSearchFiltersTogether()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid match;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            match = await SeedOrderAsync(seed, OrderStatus.Cancelled, "FO-2001", "Rana Khoury", Day(10, 12));
            await SeedOrderAsync(seed, OrderStatus.Delivered, "FO-2002", "Rana Khoury", Day(10, 13));
            await SeedOrderAsync(seed, OrderStatus.Cancelled, "FO-2003", "Rana Khoury", Day(3, 9));
            await SeedOrderAsync(seed, OrderStatus.Cancelled, "FO-2004", "Sara Haddad", Day(10, 14));
        }

        OrderHistoryViewModel history = await HistoryAsync(connectionString,
            OrderStatus.Cancelled, DateOnly.FromDateTime(Day(11, 0)), DateOnly.FromDateTime(Day(9, 0)), "  rana  ", page: 1);

        history.Rows.ShouldHaveSingleItem().Id.ShouldBe(match);
        history.TotalCount.ShouldBe(1);
        history.Search.ShouldBe("rana");
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldPageTwentyAtATimeNewestFirstAndKeepTheFilter()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            for (int i = 1; i <= 25; i++)
            {
                await SeedOrderAsync(seed, OrderStatus.Cancelled, $"FO-{3000 + i}", "Sara Haddad", Day(1, 0).AddMinutes(i));
            }

            await SeedOrderAsync(seed, OrderStatus.Delivered, "FO-3999", "Sara Haddad", Day(1, 0).AddMinutes(30));
        }

        OrderHistoryViewModel first = await HistoryAsync(connectionString, OrderStatus.Cancelled, null, null, null, page: 1);
        OrderHistoryViewModel second = await HistoryAsync(connectionString, OrderStatus.Cancelled, null, null, null, page: 2);

        first.TotalCount.ShouldBe(25);
        first.TotalPages.ShouldBe(2);
        first.Rows.Count.ShouldBe(20);
        first.Rows[0].OrderNumber.ShouldBe("FO-3025");
        second.Page.ShouldBe(2);
        second.Rows.Select(r => r.OrderNumber).ShouldBe(["FO-3005", "FO-3004", "FO-3003", "FO-3002", "FO-3001"]);
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldShowTheLastPage_WhenThePageNumberIsPastTheEnd()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            await SeedOrderAsync(seed, OrderStatus.Placed, "FO-4001", "Sara Haddad", Day(1, 0));
        }

        OrderHistoryViewModel history = await HistoryAsync(connectionString, null, null, null, null, page: 9);

        history.Page.ShouldBe(1);
        history.Rows.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldFilterByWhenTheCustomerOrderedNotWhenAdminReceivedIt()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid lastWeek;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            lastWeek = await SeedOrderAsync(seed, OrderStatus.Delivered, "FO-5001", "Sara Haddad", Day(7, 12));
        }

        DateOnly day = DateOnly.FromDateTime(Day(7, 0));
        OrderHistoryViewModel thatDay = await HistoryAsync(connectionString, null, day, day, null, page: 1);
        OrderHistoryViewModel today = await HistoryAsync(connectionString, null, DateOnly.FromDateTime(DateTime.UtcNow), null, null, page: 1);

        thatDay.Rows.ShouldHaveSingleItem().Id.ShouldBe(lastWeek);
        today.Rows.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("fo-6001")]
    [InlineData("KHOURY")]
    public async Task GetHistoryAsync_ShouldMatchTheOrderNumberOrCustomerNameInAnyCase(string search)
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid match;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            match = await SeedOrderAsync(seed, OrderStatus.Placed, "FO-6001", "Rana Khoury", Day(1, 0));
            await SeedOrderAsync(seed, OrderStatus.Placed, "FO-6002", "Sara Haddad", Day(1, 1));
        }

        OrderHistoryViewModel history = await HistoryAsync(connectionString, null, null, null, search, page: 1);

        history.Rows.ShouldHaveSingleItem().Id.ShouldBe(match);
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldTreatPercentAsText_WhenSearching()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            await SeedOrderAsync(seed, OrderStatus.Placed, "FO-7001", "Sara Haddad", Day(1, 0));
        }

        OrderHistoryViewModel history = await HistoryAsync(connectionString, null, null, null, "%", page: 1);

        history.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetDetailsAsync_ShouldIncludeItemsExtrasPaymentAndWhoMadeEachChange()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid orderId;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            Guid menuItemId = await AdminOrderSeed.AddMenuItemAsync(seed);
            ApplicationUser staff = NewUser("staff@demo.com", "Staff", "Demo");
            ApplicationUser leaver = NewUser("old@demo.com", "Old", "Cook");
            seed.Users.AddRange(staff, leaver);
            await seed.SaveChangesAsync();

            Order order = await AdminOrderSeed.AddOrderAsync(seed, OrderStatus.Placed);
            orderId = order.Id;
            seed.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                MenuItemId = menuItemId,
                Name = "Chicken Burger",
                UnitPrice = 9.50m,
                Quantity = 2,
                Extras = [new OrderItemExtra { Id = Guid.NewGuid(), Name = "Extra cheese", Price = 1.00m }]
            });
            seed.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                Amount = 21.00m,
                Method = PaymentMethod.Online,
                PaidAt = AdminOrderSeed.PlacedAt.AddMinutes(1)
            });
            seed.OrderStatusHistory.AddRange(
                History(orderId, OrderStatus.Accepted, 2, leaver.Id, null),
                History(orderId, OrderStatus.Preparing, 5, staff.Id, null),
                History(orderId, OrderStatus.Cancelled, 6, null, "Ordered by mistake"));
            await seed.SaveChangesAsync();
            seed.Users.Remove(leaver);
            await seed.SaveChangesAsync();
        }

        AdminOrderDetailsViewModel? details;
        await using (AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            details = await NewService(context).GetDetailsAsync(orderId);
        }

        details.ShouldNotBeNull();
        AdminOrderItemViewModel item = details.Items.ShouldHaveSingleItem();
        item.LineTotal.ShouldBe(21.00m);
        item.Extras.ShouldHaveSingleItem().Name.ShouldBe("Extra cheese");
        details.PaidAmount.ShouldBe(21.00m);
        details.StatusHistory.Select(h => (h.Status, h.ChangedBy)).ShouldBe(
        [
            (OrderStatus.Placed, "Customer"),
            (OrderStatus.Accepted, "Deleted user"),
            (OrderStatus.Preparing, "Staff Demo"),
            (OrderStatus.Cancelled, "Customer")
        ]);
        details.StatusHistory[^1].Note.ShouldBe("Ordered by mistake");
    }

    [Fact]
    public async Task GetDetailsAsync_ShouldReturnNull_WhenTheOrderDoesNotExist()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);

        (await NewService(context).GetDetailsAsync(Guid.NewGuid())).ShouldBeNull();
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldGiveEachRowItsPaymentMethod_WhenTheOrderIsCash()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            Guid cash = await SeedOrderAsync(seed, OrderStatus.Placed, "FO-8001", "Sara Haddad", Day(1, 0));
            await seed.Orders.Where(o => o.Id == cash).ExecuteUpdateAsync(s => s
                .SetProperty(o => o.PaymentMethod, PaymentMethod.Cash)
                .SetProperty(o => o.PaymentStatus, PaymentStatus.CashOnDelivery));
        }

        OrderHistoryViewModel history = await HistoryAsync(connectionString, null, null, null, null, page: 1);

        OrderHistoryRowViewModel row = history.Rows.ShouldHaveSingleItem();
        row.PaymentMethod.ShouldBe(PaymentMethod.Cash);
        row.IsPaid.ShouldBeFalse();
    }

    private static DateTime Day(int daysAgo, int hour) =>
        DateTime.UtcNow.Date.AddDays(-daysAgo).AddHours(hour);

    private static OrderService NewService(AdminDbContext context) =>
        new(
            new OrderRepository(context),
            new EfOutbox<AdminDbContext>(context),
            Substitute.For<IAdminNotifier>(),
            RestaurantTime.FromId("UTC"),
            NullLogger<OrderService>.Instance);

    private async Task<OrderHistoryViewModel> HistoryAsync(
        string connectionString, OrderStatus? status, DateOnly? from, DateOnly? to, string? search, int page)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return await NewService(context).GetHistoryAsync(status, from, to, search, page);
    }

    private static async Task<Guid> SeedOrderAsync(
        AdminDbContext context, OrderStatus status, string orderNumber, string customerName, DateTime placedAt)
    {
        Order order = await AdminOrderSeed.AddOrderAsync(context, status);
        await context.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.OrderNumber, orderNumber)
            .SetProperty(o => o.CustomerName, customerName)
            .SetProperty(o => o.PlacedAt, placedAt));
        return order.Id;
    }

    private static ApplicationUser NewUser(string email, string firstName, string lastName) => new()
    {
        Id = Guid.NewGuid(),
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        FirstName = firstName,
        LastName = lastName
    };

    private static OrderStatusHistory History(Guid orderId, OrderStatus status, int minutesAfterPlaced, Guid? userId, string? note) => new()
    {
        Id = Guid.NewGuid(),
        OrderId = orderId,
        Status = status,
        ChangedAt = AdminOrderSeed.PlacedAt.AddMinutes(minutesAfterPlaced),
        ChangedByUserId = userId,
        Note = note
    };
}
