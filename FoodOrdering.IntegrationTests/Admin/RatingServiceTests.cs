using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Admin.Web.Services;
using FoodOrdering.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.IntegrationTests.Admin;

[Collection(PostgresCollection.Name)]
public class RatingServiceTests(PostgresFixture postgres)
{
    private static readonly DateTime RatedAt = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetDishRatingsAsync_ShouldReturnTheRoundedAverageCountDistributionAndLatestComments()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid burger;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (burger, Guid fries) = await SeedDishesAsync(seed);
            await RateAsync(seed, burger, 5, "Best burger in town", 1);
            await RateAsync(seed, burger, 4, null, 2);
            await RateAsync(seed, burger, 4, "  ", 3);
            await RateAsync(seed, fries, 1, "Cold", 4);
        }

        DishRatingsViewModel? dish = await DishAsync(connectionString, burger);

        dish.ShouldNotBeNull();
        dish.DishName.ShouldBe("Chicken Burger");
        dish.Average.ShouldBe(4.3);
        dish.Count.ShouldBe(3);
        dish.HasRatings.ShouldBeTrue();
        dish.Distribution.ShouldBe([0, 0, 0, 2, 1]);
        dish.LatestComments.ShouldHaveSingleItem().Comment.ShouldBe("Best burger in town");
        dish.AiSummary.ShouldBeNull();
    }

    [Fact]
    public async Task GetDishRatingsAsync_ShouldShowNoRatingsYetInsteadOfAnError_WhenTheDishHasNone()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid burger;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (burger, _) = await SeedDishesAsync(seed);
        }

        DishRatingsViewModel? dish = await DishAsync(connectionString, burger);

        dish.ShouldNotBeNull();
        dish.HasRatings.ShouldBeFalse();
        dish.Average.ShouldBeNull();
        dish.Count.ShouldBe(0);
        dish.Distribution.ShouldBe([0, 0, 0, 0, 0]);
        dish.LatestComments.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetDishRatingsAsync_ShouldReturnNull_WhenTheDishDoesNotExist()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();

        (await DishAsync(connectionString, Guid.NewGuid())).ShouldBeNull();
    }

    [Fact]
    public async Task GetRatingsAsync_ShouldFilterByDishAndStarsNewestFirstByRatedAt()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid burger;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (burger, Guid fries) = await SeedDishesAsync(seed);
            await RateAsync(seed, burger, 2, "Too salty", 1);
            await RateAsync(seed, burger, 2, "Dry bun", 5);
            await RateAsync(seed, burger, 5, "Great", 3);
            await RateAsync(seed, fries, 2, "Soggy", 4);
        }

        RatingsListViewModel list = await ListAsync(connectionString, burger, 2, page: 1);

        list.TotalCount.ShouldBe(2);
        list.Rows.Select(r => r.Comment).ShouldBe(["Dry bun", "Too salty"]);
        list.Rows.ShouldAllBe(r => r.DishName == "Chicken Burger" && r.Stars == 2);
        list.Rows[0].RatedAt.ShouldBe(RatedAt.AddHours(5));
    }

    [Fact]
    public async Task GetRatingsAsync_ShouldPageTwentyAtATimeAndKeepTheFilter()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid burger;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (burger, Guid fries) = await SeedDishesAsync(seed);
            for (int i = 1; i <= 25; i++)
            {
                await RateAsync(seed, burger, 4, $"Visit {i}", i);
            }

            await RateAsync(seed, fries, 4, "Not this one", 30);
        }

        RatingsListViewModel second = await ListAsync(connectionString, burger, null, page: 2);

        second.TotalCount.ShouldBe(25);
        second.TotalPages.ShouldBe(2);
        second.Page.ShouldBe(2);
        second.Rows.Select(r => r.Comment).ShouldBe(["Visit 5", "Visit 4", "Visit 3", "Visit 2", "Visit 1"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task GetRatingsAsync_ShouldIgnoreTheStarsFilter_WhenItIsNotOneToFive(int stars)
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (Guid burger, _) = await SeedDishesAsync(seed);
            await RateAsync(seed, burger, 3, null, 1);
        }

        RatingsListViewModel list = await ListAsync(connectionString, null, stars, page: 1);

        list.Stars.ShouldBeNull();
        list.Rows.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetRatingsAsync_ShouldOfferOnlyRatedDishesInTheDropdown()
    {
        string connectionString = await postgres.CreateMigratedDatabaseAsync<AdminDbContext>();
        Guid burger;
        await using (AdminDbContext seed = postgres.NewDbContext<AdminDbContext>(connectionString))
        {
            (burger, _) = await SeedDishesAsync(seed);
            await RateAsync(seed, burger, 5, null, 1);
        }

        RatingsListViewModel list = await ListAsync(connectionString, null, null, page: 1);

        list.Dishes.ShouldHaveSingleItem().Text.ShouldBe("Chicken Burger");
    }

    private async Task<DishRatingsViewModel?> DishAsync(string connectionString, Guid dishId)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return await NewService(context).GetDishRatingsAsync(dishId);
    }

    private async Task<RatingsListViewModel> ListAsync(string connectionString, Guid? dishId, int? stars, int page)
    {
        await using AdminDbContext context = postgres.NewDbContext<AdminDbContext>(connectionString);
        return await NewService(context).GetRatingsAsync(dishId, stars, page);
    }

    private static RatingService NewService(AdminDbContext context) =>
        new(new RatingRepository(context), NullLogger<RatingService>.Instance);

    private static async Task<(Guid Burger, Guid Fries)> SeedDishesAsync(AdminDbContext context)
    {
        var category = new Category { Id = Guid.NewGuid(), Name = "Mains", SortOrder = 1 };
        var burger = new MenuItem { Id = Guid.NewGuid(), CategoryId = category.Id, Name = "Chicken Burger", Price = 9.50m };
        var fries = new MenuItem { Id = Guid.NewGuid(), CategoryId = category.Id, Name = "Fries", Price = 3.00m };
        context.Categories.Add(category);
        context.MenuItems.AddRange(burger, fries);
        await context.SaveChangesAsync();
        return (burger.Id, fries.Id);
    }

    private static async Task RateAsync(AdminDbContext context, Guid dishId, int stars, string? comment, int hoursAfter)
    {
        Order order = await AdminOrderSeed.AddOrderAsync(context, OrderStatus.Delivered);
        context.Ratings.Add(new Rating
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            MenuItemId = dishId,
            CustomerName = "Sara Haddad",
            Stars = stars,
            Comment = comment,
            RatedAt = RatedAt.AddHours(hoursAfter)
        });
        await context.SaveChangesAsync();
    }
}
