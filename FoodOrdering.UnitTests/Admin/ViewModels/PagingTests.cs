using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class PagingTests
{
    [Theory]
    [InlineData(1, 0, 1, 0)]
    [InlineData(1, 20, 1, 1)]
    [InlineData(2, 21, 2, 2)]
    [InlineData(9, 45, 3, 3)]
    [InlineData(-4, 45, 1, 3)]
    public void Of_ShouldKeepThePageWithinThePages_WhenGivenAnyPage(int requested, int totalCount, int page, int totalPages)
    {
        Paging paging = Paging.Of(requested, totalCount);

        paging.Page.ShouldBe(page);
        paging.TotalPages.ShouldBe(totalPages);
        paging.Skip.ShouldBe((page - 1) * Paging.PageSize);
    }

    [Fact]
    public void Links_ShouldListEveryPage_WhenThereAreFewPages()
    {
        new Paging(2, 5).Links().ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public void Links_ShouldShowGapsAroundTheCurrentPage_WhenThereAreManyPages()
    {
        new Paging(10, 20).Links().ShouldBe([1, null, 8, 9, 10, 11, 12, null, 20]);
    }

    [Fact]
    public void Links_ShouldShowOneGap_WhenOnTheFirstPage()
    {
        new Paging(1, 8).Links().ShouldBe([1, 2, 3, null, 8]);
    }

    [Fact]
    public void Links_ShouldBeEmpty_WhenThereAreNoPages()
    {
        new Paging(1, 0).Links().ShouldBeEmpty();
    }

    [Fact]
    public void Pager_ShouldKeepTheRatingFilters_WhenGoingToAnotherPage()
    {
        Guid dishId = Guid.NewGuid();
        var model = new RatingsListViewModel { DishId = dishId, Stars = 5, Page = 2, TotalPages = 3 };

        model.Pager.RouteFor(3).ShouldBe(new Dictionary<string, string>
        {
            ["dishId"] = dishId.ToString(),
            ["stars"] = "5",
            ["page"] = "3"
        }, ignoreOrder: true);
    }
}
