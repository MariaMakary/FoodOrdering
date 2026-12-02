using System.Net;
using System.Security.Claims;
using Admin.Web;
using Admin.Web.Controllers;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shared.Contracts.Formatting;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin;

public class RatingsPagesTests
{
    private static readonly Guid DishId = Guid.NewGuid();
    private static readonly DateTime RatedAt = new(2026, 11, 28, 12, 30, 0, DateTimeKind.Utc);

    private readonly IRatingService _ratings = Substitute.For<IRatingService>();

    [Fact]
    public async Task Dish_ShouldShowTheAverageChartStarsAndComments_WhenTheDishHasRatings()
    {
        _ratings.GetDishRatingsAsync(DishId, Arg.Any<CancellationToken>()).Returns(new DishRatingsViewModel
        {
            DishId = DishId,
            DishName = "Chicken Shawarma",
            Average = 4.3,
            Count = 3,
            Distribution = [0, 0, 0, 2, 1],
            LatestComments = [Row(5, "Best wrap in town")]
        });

        string body = await GetPageAsync($"/Ratings/Dish/{DishId}");

        body.ShouldContain("Chicken Shawarma");
        body.ShouldContain("4.3");
        body.ShouldContain("from 3 ratings");
        body.ShouldContain("id=\"rt-chart\"");
        body.ShouldContain("chart.umd.min.js");
        body.ShouldContain("aria-label=\"4.3 out of 5 stars\"");
        body.ShouldContain("aria-label=\"5 out of 5 stars\"");
        body.ShouldContain("Best wrap in town");
        body.ShouldNotContain("AI summary");
    }

    [Fact]
    public async Task Dish_ShouldShowAnEmptyStateWithoutAChart_WhenTheDishHasNoRatings()
    {
        _ratings.GetDishRatingsAsync(DishId, Arg.Any<CancellationToken>()).Returns(new DishRatingsViewModel
        {
            DishId = DishId,
            DishName = "Fattoush"
        });

        string body = await GetPageAsync($"/Ratings/Dish/{DishId}");

        body.ShouldContain("Fattoush");
        body.ShouldContain("Nobody has rated this dish yet.");
        body.ShouldNotContain("id=\"rt-chart\"");
        body.ShouldNotContain("chart.umd.min.js");
    }

    [Fact]
    public async Task Dish_ShouldSayThereAreNoWrittenComments_WhenRatingsHaveStarsOnly()
    {
        _ratings.GetDishRatingsAsync(DishId, Arg.Any<CancellationToken>()).Returns(new DishRatingsViewModel
        {
            DishId = DishId,
            DishName = "Fattoush",
            Average = 4,
            Count = 1,
            Distribution = [0, 0, 0, 1, 0]
        });

        string body = await GetPageAsync($"/Ratings/Dish/{DishId}");

        body.ShouldContain("No written comments yet.");
    }

    [Fact]
    public async Task Dish_ShouldShowTheAiSummaryBox_WhenTheSummaryHasText()
    {
        _ratings.GetDishRatingsAsync(DishId, Arg.Any<CancellationToken>()).Returns(new DishRatingsViewModel
        {
            DishId = DishId,
            DishName = "Fattoush",
            AiSummary = "Fresh and crunchy, a little too salty for some."
        });

        string body = await GetPageAsync($"/Ratings/Dish/{DishId}");

        body.ShouldContain("AI summary");
        body.ShouldContain("Fresh and crunchy, a little too salty for some.");
    }

    [Fact]
    public async Task Index_ShouldListTheRatingsWithStarsAndALinkToTheDish()
    {
        _ratings.GetRatingsAsync(null, null, 1, Arg.Any<CancellationToken>()).Returns(new RatingsListViewModel
        {
            TotalCount = 2,
            TotalPages = 1,
            Rows = [Row(4, "Tasty"), Row(2, null)],
            Dishes = [new SelectListItem("Chicken Shawarma", DishId.ToString())]
        });

        string body = await GetPageAsync("/Ratings");

        body.ShouldContain("2 ratings");
        body.ShouldContain($"href=\"/Ratings/Dish/{DishId}\"");
        body.ShouldContain("aria-label=\"4 out of 5 stars\"");
        body.ShouldContain("aria-label=\"2 out of 5 stars\"");
        body.ShouldContain("Tasty");
        body.ShouldContain("No comment");
        body.ShouldContain("28 Nov 2026, 14:30");
        body.ShouldNotContain("class=\"pagination\"");
    }

    [Fact]
    public async Task Index_ShouldShowTheNoRatingsYetState_WhenThereAreNoRatings()
    {
        _ratings.GetRatingsAsync(null, null, 1, Arg.Any<CancellationToken>()).Returns(new RatingsListViewModel());

        string body = await GetPageAsync("/Ratings");

        body.ShouldContain("No ratings yet.");
        body.ShouldNotContain("<table");
    }

    [Fact]
    public async Task Index_ShouldOfferToClearTheFilter_WhenTheFilterMatchesNothing()
    {
        _ratings.GetRatingsAsync(null, 1, 1, Arg.Any<CancellationToken>()).Returns(new RatingsListViewModel { Stars = 1 });

        string body = await GetPageAsync("/Ratings?stars=1");

        body.ShouldContain("No ratings match this filter.");
        body.ShouldContain("Show every rating");
    }

    [Fact]
    public async Task Index_ShouldShowPagesThatKeepTheFilters_WhenThereIsMoreThanOnePage()
    {
        _ratings.GetRatingsAsync(DishId, 5, 2, Arg.Any<CancellationToken>()).Returns(new RatingsListViewModel
        {
            DishId = DishId,
            Stars = 5,
            Page = 2,
            TotalPages = 3,
            TotalCount = 45,
            Rows = [Row(5, null)],
            Dishes = [new SelectListItem("Chicken Shawarma", DishId.ToString(), true)]
        });

        string body = await GetPageAsync($"/Ratings?dishId={DishId}&stars=5&page=2");

        body.ShouldContain("Page 2 of 3");
        body.ShouldContain($"/Ratings?dishId={DishId}&amp;stars=5&amp;page=3");
        body.ShouldContain("Stats for Chicken Shawarma");
    }

    private static RatingRowViewModel Row(int stars, string? comment) => new()
    {
        DishId = DishId,
        DishName = "Chicken Shawarma",
        Stars = stars,
        Comment = comment,
        CustomerName = "Rami Haddad",
        RatedAt = RatedAt
    };

    private async Task<string> GetPageAsync(string path)
    {
        await using WebApplication app = await StartAsync();

        HttpResponseMessage response = await app.GetTestClient().GetAsync(path);
        string body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return body;
    }

    private async Task<WebApplication> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(RatingsController).Assembly.GetName().Name,
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAdminIdentity();
        builder.Services.AddControllersWithViews();
        builder.Services.AddSingleton(_ratings);
        builder.Services.AddSingleton(RestaurantTime.FromId("Asia/Beirut"));
        builder.Services.AddSingleton(Substitute.For<IDashboardService>());

        WebApplication app = builder.Build();
        app.UseRouting();
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Name, "manager@demo.com"),
                    new Claim(ClaimTypes.Role, AdminRoles.Manager)
                ],
                "Test"));
            return next(context);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute(name: "default", pattern: "{controller=Dashboard}/{action=Index}/{id?}");

        await app.StartAsync();
        return app;
    }
}
