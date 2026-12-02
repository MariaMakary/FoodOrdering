using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Options;
using Admin.Web.Repositories;
using Admin.Web.Services;
using NSubstitute;
using Shared.Contracts.Enums;
using Shouldly;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FoodOrdering.UnitTests.Admin.Services;

public class DashboardServiceTests
{
    private static readonly DateTime StartUtc = new(2026, 11, 29, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndUtc = new(2026, 11, 30, 22, 0, 0, DateTimeKind.Utc);

    private readonly IDashboardRepository _dashboard = Substitute.For<IDashboardRepository>();
    private readonly DashboardService _service;

    public DashboardServiceTests()
    {
        _dashboard.GetLatestAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _service = new DashboardService(
            _dashboard,
            MsOptions.Create(new RestaurantOptions { TimeZone = "Asia/Beirut" }),
            new FixedTimeProvider(new DateTimeOffset(2026, 11, 29, 23, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldCountTodayInTheRestaurantsTimeZone()
    {
        _dashboard.CountPlacedBetweenAsync(StartUtc, EndUtc, Arg.Any<CancellationToken>()).Returns(7);
        _dashboard.SumPaidRevenueBetweenAsync(StartUtc, EndUtc, Arg.Any<CancellationToken>()).Returns(154.50m);
        _dashboard.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(2);

        DashboardViewModel model = await _service.GetDashboardAsync("Staff", "Rana");

        model.Today.ShouldBe(new DateOnly(2026, 11, 30));
        model.TodayOrders.ShouldBe(7);
        model.TodayRevenue.ShouldBe(154.50m);
        model.PendingOrders.ShouldBe(2);
        model.UserRole.ShouldBe("Staff");
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldRoundTheAverageRatingToOneDecimal()
    {
        _dashboard.AverageStarsAsync(Arg.Any<CancellationToken>()).Returns(4.26);

        DashboardViewModel model = await _service.GetDashboardAsync("Admin", "Rana");

        model.AverageRating.ShouldBe(4.3);
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldShowZerosAndNoRating_WhenThereIsNoData()
    {
        _dashboard.AverageStarsAsync(Arg.Any<CancellationToken>()).Returns((double?)null);
        _dashboard.GetLatestAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

        DashboardViewModel model = await _service.GetDashboardAsync("Manager", "Rana");

        model.TodayOrders.ShouldBe(0);
        model.TodayRevenue.ShouldBe(0m);
        model.PendingOrders.ShouldBe(0);
        model.AverageRating.ShouldBeNull();
        model.LatestOrders.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldAskForTheFiveLatestOrders()
    {
        var order = new Order { Id = Guid.NewGuid(), OrderNumber = "FO-1042", Status = OrderStatus.Placed };
        _dashboard.GetLatestAsync(DashboardViewModel.LatestOrdersCount, Arg.Any<CancellationToken>()).Returns([order]);

        DashboardViewModel model = await _service.GetDashboardAsync("Admin", "Rana");

        model.LatestOrders.ShouldHaveSingleItem().OrderNumber.ShouldBe("FO-1042");
        DashboardViewModel.LatestOrdersCount.ShouldBe(5);
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldShowTheOrderTimeInTheRestaurantsTimeZone()
    {
        var order = new Order { Id = Guid.NewGuid(), OrderNumber = "FO-1043", PlacedAt = new DateTime(2026, 11, 29, 22, 41, 0, DateTimeKind.Utc) };
        _dashboard.GetLatestAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([order]);

        DashboardViewModel model = await _service.GetDashboardAsync("Admin", "Rana");

        model.LatestOrders.ShouldHaveSingleItem().PlacedAtLocal.ShouldBe(new TimeOnly(0, 41));
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldGreetTheUserForTheRestaurantsTimeOfDay()
    {
        DashboardViewModel model = await _service.GetDashboardAsync("Staff", "Rana");

        model.Greeting.ShouldBe("Good evening, Rana");
        model.DateLine.ShouldBe("Monday 30 November · Beirut");
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldSayMorning_WhenItIsMorningInTheRestaurant()
    {
        var service = new DashboardService(
            _dashboard,
            MsOptions.Create(new RestaurantOptions { TimeZone = "Asia/Beirut" }),
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 2, 7, 0, 0, TimeSpan.Zero)));

        DashboardViewModel model = await service.GetDashboardAsync("Staff", null);

        model.Greeting.ShouldBe("Good morning");
        model.DateLine.ShouldBe("Wednesday 2 December · Beirut");
    }

    [Theory]
    [InlineData(0, DashboardTexts.CaughtUpText)]
    [InlineData(1, DashboardTexts.PendingOneText)]
    [InlineData(3, DashboardTexts.PendingManyText)]
    public async Task GetDashboardAsync_ShouldDescribeThePendingOrders(int pending, string expected)
    {
        _dashboard.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(pending);

        DashboardViewModel model = await _service.GetDashboardAsync("Staff", "Rana");

        model.PendingText.ShouldBe(expected);
    }

    [Fact]
    public async Task CountPendingAsync_ShouldReturnTheRepositorysCount()
    {
        _dashboard.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(6);

        int pending = await _service.CountPendingAsync();

        pending.ShouldBe(6);
    }
}
