using Client.Web.Data;
using Client.Web.Models.Entities;
using Client.Web.Repositories;
using FoodOrdering.IntegrationTests.Infrastructure;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Client;

[Collection(PostgresCollection.Name)]
public class RecommendationRepositoryTests(PostgresFixture postgres)
{
    private readonly ClientMenuSeed _seed = new();
    private int _orderNumber = 1000;

    [Fact]
    public async Task GetOrderHistoryAsync_ShouldReturnNoOrder_WhenTheCustomerNeverOrdered()
    {
        await using ClientDbContext context = await NewContextAsync();

        CustomerOrderHistory history = await new RecommendationRepository(context).GetOrderHistoryAsync(_seed.Sara.Id, 10);

        history.ShouldBe(CustomerOrderHistory.Empty);
    }

    [Fact]
    public async Task GetOrderHistoryAsync_ShouldReturnTheLatestOrderAndTheDishesOfTheLastOrdersThatWereNotCancelled()
    {
        await using ClientDbContext context = await NewContextAsync();
        await AddOrderAsync(context, _seed.Sara.Id, OrderStatus.Delivered, (_seed.Lemonade, 1));
        await AddOrderAsync(context, _seed.Sara.Id, OrderStatus.Delivered, (_seed.ChickenBurger, 2), (_seed.Lemonade, 1));
        await AddOrderAsync(context, _seed.Omar.Id, OrderStatus.Delivered, (_seed.BeefBurger, 1));
        Guid latest = await AddOrderAsync(context, _seed.Sara.Id, OrderStatus.Cancelled, (_seed.BeefBurger, 1));

        CustomerOrderHistory history = await new RecommendationRepository(context).GetOrderHistoryAsync(_seed.Sara.Id, 1);

        history.LatestOrderId.ShouldBe(latest);
        history.DishNames.ShouldBe(["Chicken Burger", "Lemonade"], ignoreOrder: true);
    }

    [Fact]
    public async Task GetAvailableDishesAsync_ShouldSkipDeletedAndUnavailableDishes()
    {
        await using ClientDbContext context = await NewContextAsync();
        MenuItem lemonade = await context.MenuItems.FindAsync(_seed.Lemonade.Id) ?? throw new InvalidOperationException();
        lemonade.IsAvailable = false;
        await context.SaveChangesAsync();

        List<MenuItem> dishes = await new RecommendationRepository(context).GetAvailableDishesAsync();

        dishes.Select(d => d.Name).ShouldBe(["Beef Burger", "Chicken Burger"]);
        dishes.ShouldAllBe(d => d.Category.Name == "Burgers");
    }

    [Fact]
    public async Task GetMostOrderedDishIdsAsync_ShouldRankByQuantityAndSkipCancelledOrders()
    {
        await using ClientDbContext context = await NewContextAsync();
        await AddOrderAsync(context, _seed.Sara.Id, OrderStatus.Delivered, (_seed.Lemonade, 3), (_seed.BeefBurger, 1));
        await AddOrderAsync(context, _seed.Omar.Id, OrderStatus.Delivered, (_seed.ChickenBurger, 2));
        await AddOrderAsync(context, _seed.Omar.Id, OrderStatus.Rejected, (_seed.BeefBurger, 5));

        List<Guid> ids = await new RecommendationRepository(context).GetMostOrderedDishIdsAsync(2);

        ids.ShouldBe([_seed.Lemonade.Id, _seed.ChickenBurger.Id]);
    }

    private async Task<ClientDbContext> NewContextAsync()
    {
        ClientDbContext context = await postgres.CreateDbContextAsync<ClientDbContext>();
        await _seed.SaveAsync(context);
        return context;
    }

    private async Task<Guid> AddOrderAsync(ClientDbContext context, Guid customerId, OrderStatus status, params (MenuItem Dish, int Quantity)[] lines)
    {
        Guid orderId = Guid.NewGuid();
        context.Orders.Add(new Order
        {
            Id = orderId,
            OrderNumber = $"FO-{_orderNumber++}",
            CustomerId = customerId,
            DeliveryType = DeliveryType.Pickup,
            PaymentMethod = PaymentMethod.Cash,
            PaymentStatus = PaymentStatus.CashOnDelivery,
            Status = status,
            Total = lines.Sum(l => l.Dish.Price * l.Quantity),
            LastStatusChangedAt = DateTime.UtcNow,
            Items = lines.Select(l => new OrderItem
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                MenuItemId = l.Dish.Id,
                Name = l.Dish.Name,
                UnitPrice = l.Dish.Price,
                Quantity = l.Quantity
            }).ToList()
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        return orderId;
    }
}
