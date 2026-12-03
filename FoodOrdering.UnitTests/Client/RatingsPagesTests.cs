using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Client.Web;
using Client.Web.Controllers;
using Client.Web.Models.Identity;
using Client.Web.Models.ViewModels;
using Client.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Client;

public partial class RatingsPagesTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid OrderId = Guid.NewGuid();
    private static readonly Guid DishId = Guid.NewGuid();

    private readonly IRatingService _ratings = Substitute.For<IRatingService>();

    public RatingsPagesTests()
    {
        _ratings.GetRateFormAsync(OrderId, CustomerId, Arg.Any<CancellationToken>())
            .Returns(ServiceResult<RateOrderViewModel>.Success(new RateOrderViewModel
            {
                OrderId = OrderId,
                OrderNumber = "FO-1000",
                Dishes = [new RateDishViewModel { MenuItemId = DishId, Name = "Fattoush" }]
            }));
        _ratings.SubmitAsync(CustomerId, Arg.Any<RateOrderViewModel>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
    }

    [Fact]
    public async Task Create_ShouldSaveTheRatingsAndGoBackToTheOrder_WhenTheFormIsSubmitted()
    {
        await using WebApplication app = await StartAsync();
        HttpClient client = app.GetTestClient();

        HttpResponseMessage page = await client.GetAsync($"/Ratings/Create/{OrderId}");
        string body = await page.Content.ReadAsStringAsync();
        page.StatusCode.ShouldBe(HttpStatusCode.OK, body);

        string action = FormAction().Match(body).Groups[1].Value;
        action.ShouldBe($"/Ratings/Create/{OrderId}");

        var post = new HttpRequestMessage(HttpMethod.Post, action)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = AntiforgeryToken().Match(body).Groups[1].Value,
                ["OrderId"] = OrderId.ToString(),
                ["OrderNumber"] = "FO-1000",
                ["Dishes[0].MenuItemId"] = DishId.ToString(),
                ["Dishes[0].Name"] = "Fattoush",
                ["Dishes[0].Stars"] = "4"
            })
        };
        post.Headers.Add("Cookie", page.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

        HttpResponseMessage response = await client.SendAsync(post);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect, await response.Content.ReadAsStringAsync());
        response.Headers.Location!.OriginalString.ShouldBe($"/Orders/Details/{OrderId}");
        await _ratings.Received(1).SubmitAsync(
            CustomerId,
            Arg.Is<RateOrderViewModel>(m => m.OrderId == OrderId && m.Dishes.Single().Stars == 4),
            Arg.Any<CancellationToken>());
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
        builder.Services.AddClientIdentity();
        builder.Services.AddClientMvc();
        builder.Services.AddSingleton(_ratings);
        builder.Services.AddSingleton(Substitute.For<IAccountService>());
        ICartService cart = Substitute.For<ICartService>();
        cart.GetCartAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new CartViewModel());
        builder.Services.AddSingleton(cart);

        WebApplication app = builder.Build();
        app.UseRouting();
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, CustomerId.ToString()),
                    new Claim(ClaimTypes.Name, "rami@example.com"),
                    new Claim(ClaimTypes.Role, ClientRoles.Customer)
                ],
                "Test"));
            return next(context);
        });
        app.UseAuthorization();
        app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

        await app.StartAsync();
        return app;
    }

    [GeneratedRegex("<form(?=[^>]*novalidate)[^>]*action=\"([^\"]+)\"")]
    private static partial Regex FormAction();

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
