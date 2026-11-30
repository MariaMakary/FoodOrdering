using Admin.Web.Data;
using Admin.Web.Hubs;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Identity;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shared.Contracts.Enums;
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
}
