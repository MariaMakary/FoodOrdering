using Admin.Web.Services;
using Admin.Web.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewComponents;

public class PendingOrdersBadgeViewComponentTests
{
    private readonly IDashboardService _dashboard = Substitute.For<IDashboardService>();

    [Fact]
    public async Task InvokeAsync_ShouldShowThePendingCountFromTheService()
    {
        _dashboard.CountPendingAsync(Arg.Any<CancellationToken>()).Returns(4);

        ViewViewComponentResult result = (await NewComponent().InvokeAsync()).ShouldBeOfType<ViewViewComponentResult>();

        result.ViewData.ShouldNotBeNull().Model.ShouldBe(4);
    }

    [Fact]
    public async Task InvokeAsync_ShouldPassTheRequestCancellationToken()
    {
        using var cancel = new CancellationTokenSource();
        var httpContext = new DefaultHttpContext { RequestAborted = cancel.Token };

        await NewComponent(httpContext).InvokeAsync();

        await _dashboard.Received(1).CountPendingAsync(cancel.Token);
    }

    private PendingOrdersBadgeViewComponent NewComponent(HttpContext? httpContext = null) => new(_dashboard)
    {
        ViewComponentContext = new ViewComponentContext
        {
            ViewContext = new ViewContext { HttpContext = httpContext ?? new DefaultHttpContext() }
        }
    };
}
