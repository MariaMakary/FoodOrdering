using System.Net;
using System.Text;
using System.Text.Json;
using Client.Web.Options;
using Client.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class AiServiceTests
{
    private const string ApiKey = "test-key";
    private static readonly IReadOnlyList<string> PastDishes = ["Classic Cheeseburger", "Classic Cheeseburger", "Truffle Parmesan Fries"];
    private static readonly IReadOnlyList<AiMenuDish> Menu =
    [
        new("Classic Cheeseburger", "Burgers"),
        new("Margherita", "Pizza"),
        new("Tiramisu", "Desserts"),
        new("Iced Latte", "Drinks")
    ];

    [Fact]
    public async Task SuggestDishesAsync_ShouldReturnTheTrimmedDistinctNamesFromTheAnswer()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Answer("[\" Margherita \", \"Tiramisu\", \"margherita\", \"Iced Latte\", \"Pepperoni\"]")));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBe(["Margherita", "Tiramisu", "Iced Latte"]);
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldSendTheOrdersAndMenuToTheConfiguredModel()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Answer("[\"Margherita\"]")));

        await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        HttpRequestMessage request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri!.ToString().ShouldBe("https://ai.example.com/v1beta/models/gemini-test:generateContent");
        request.Headers.GetValues(AiService.ApiKeyHeader).ShouldBe([ApiKey]);
        string body = handler.Bodies.ShouldHaveSingleItem();
        body.ShouldContain("Classic Cheeseburger: 2");
        body.ShouldContain("Tiramisu: Desserts");
        body.ShouldContain("\"responseMimeType\":\"application/json\"");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SuggestDishesAsync_ShouldReturnNoNames_WhenTheApiFails(HttpStatusCode status)
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent("{\"error\":{\"message\":\"API key not valid\"}}")
        }));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldReturnNoNames_WhenTheCallTimesOut()
    {
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return Answer("[\"Margherita\"]");
        });

        IReadOnlyList<string> names = await NewService(handler, TimeSpan.FromMilliseconds(50)).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldReturnNoNames_WhenTheAiServiceCannotBeReached()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("No such host is known."));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Margherita, Tiramisu and Iced Latte")]
    [InlineData("{\"dishes\": [\"Margherita\"]}")]
    public async Task SuggestDishesAsync_ShouldReturnNoNames_WhenTheAnswerIsNotAJsonListOfNames(string text)
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Answer(text)));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldReturnNoNames_WhenTheAnswerHasNoCandidates()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"candidates\":[]}", Encoding.UTF8, "application/json")
        }));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldNotCallTheApi_WhenNoApiKeyIsSet()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Answer("[\"Margherita\"]")));

        IReadOnlyList<string> names = await NewService(handler, apiKey: "").SuggestDishesAsync(PastDishes, Menu, 3);

        names.ShouldBeEmpty();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldNotCallTheApi_WhenTheCustomerHasNoPastDishes()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Answer("[\"Margherita\"]")));

        IReadOnlyList<string> names = await NewService(handler).SuggestDishesAsync([], Menu, 3);

        names.ShouldBeEmpty();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task SuggestDishesAsync_ShouldStop_WhenTheCallerCancels()
    {
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return Answer("[\"Margherita\"]");
        });
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Should.ThrowAsync<OperationCanceledException>(
            () => NewService(handler).SuggestDishesAsync(PastDishes, Menu, 3, cancel.Token));
    }

    private static AiService NewService(StubHandler handler, TimeSpan? timeout = null, string apiKey = ApiKey)
    {
        var options = new AiOptions
        {
            ApiKey = apiKey,
            Model = "gemini-test",
            BaseUrl = "https://ai.example.com/v1beta",
            Timeout = timeout ?? TimeSpan.FromSeconds(5)
        };

        return new AiService(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(options), NullLogger<AiService>.Instance);
    }

    private static HttpResponseMessage Answer(string text)
    {
        string json = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text } } } } } });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return await respond(request, cancellationToken);
        }
    }
}
