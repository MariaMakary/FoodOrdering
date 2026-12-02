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

        DashboardViewModel model = await _service.GetDashboardAsync("Staff");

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

        DashboardViewModel model = await _service.GetDashboardAsync("Admin");

        model.AverageRating.ShouldBe(4.3);
    }

    [Fact]
    public async Task GetDashboardAsync_ShouldShowZerosAndNoRating_WhenThereIsNoData()
    {
        _dashboard.AverageStarsAsync(Arg.Any<CancellationToken>()).Returns((double?)null);
        _dashboard.GetLatestAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);

        DashboardViewModel model = await _service.GetDashboardAsync("Manager");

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

        DashboardViewModel model = await _service.GetDashboardAsync("Admin");

        model.LatestOrders.ShouldHaveSingleItem().OrderNumber.ShouldBe("FO-1042");
        DashboardViewModel.LatestOrdersCount.ShouldBe(5);
    }
}
