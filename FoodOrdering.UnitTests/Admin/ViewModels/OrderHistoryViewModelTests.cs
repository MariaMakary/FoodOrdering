using Admin.Web.Models.ViewModels;
using Shared.Contracts.Enums;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class OrderHistoryViewModelTests
{
    [Fact]
    public void RouteFor_ShouldKeepEveryFilter_WhenGoingToAnotherPage()
    {
        var model = new OrderHistoryViewModel
        {
            Status = OrderStatus.Delivered,
            From = new DateOnly(2026, 11, 1),
            To = new DateOnly(2026, 11, 30),
            Search = "sara",
            Page = 1,
            TotalPages = 3
        };

        Dictionary<string, string> route = model.RouteFor(2);

        route.ShouldBe(new Dictionary<string, string>
        {
            ["status"] = "Delivered",
            ["from"] = "2026-11-01",
            ["to"] = "2026-11-30",
            ["search"] = "sara",
            ["page"] = "2"
        }, ignoreOrder: true);
    }

    [Fact]
    public void RouteFor_ShouldHaveOnlyThePage_WhenThereAreNoFilters()
    {
        var model = new OrderHistoryViewModel { Search = "  " };

        model.RouteFor(4).ShouldBe(new Dictionary<string, string> { ["page"] = "4" }, ignoreOrder: true);
    }

    [Fact]
    public void IsFiltered_ShouldBeFalse_WhenNoFilterIsSet()
    {
        new OrderHistoryViewModel().IsFiltered.ShouldBeFalse();
    }

    [Fact]
    public void IsFiltered_ShouldBeTrue_WhenOnlyADateIsSet()
    {
        new OrderHistoryViewModel { To = new DateOnly(2026, 11, 30) }.IsFiltered.ShouldBeTrue();
    }

    [Fact]
    public void PageLinks_ShouldListEveryPage_WhenThereAreFewPages()
    {
        new OrderHistoryViewModel { Page = 2, TotalPages = 5 }.PageLinks().ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public void PageLinks_ShouldShowGapsAroundTheCurrentPage_WhenThereAreManyPages()
    {
        new OrderHistoryViewModel { Page = 10, TotalPages = 20 }.PageLinks().ShouldBe([1, null, 8, 9, 10, 11, 12, null, 20]);
    }

    [Fact]
    public void PageLinks_ShouldShowOneGap_WhenOnTheFirstPage()
    {
        new OrderHistoryViewModel { Page = 1, TotalPages = 8 }.PageLinks().ShouldBe([1, 2, 3, null, 8]);
    }

    [Fact]
    public void PageLinks_ShouldBeEmpty_WhenThereAreNoPages()
    {
        new OrderHistoryViewModel { TotalPages = 0 }.PageLinks().ShouldBeEmpty();
    }
}
