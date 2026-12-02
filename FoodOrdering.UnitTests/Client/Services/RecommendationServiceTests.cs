using Client.Web.Models.Entities;
using Client.Web.Models.ViewModels;
using Client.Web.Repositories;
using Client.Web.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Client.Services;

public class RecommendationServiceTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid LatestOrderId = Guid.NewGuid();
    private static readonly Category Burgers = new() { Id = Guid.NewGuid(), Name = "Burgers" };
    private static readonly Category Pizza = new() { Id = Guid.NewGuid(), Name = "Pizza" };
    private static readonly Category Desserts = new() { Id = Guid.NewGuid(), Name = "Desserts" };
    private static readonly MenuItem Cheeseburger = Dish("Classic Cheeseburger", Burgers);
    private static readonly MenuItem Margherita = Dish("Margherita", Pizza);
    private static readonly MenuItem Pepperoni = Dish("Pepperoni", Pizza);
    private static readonly MenuItem Tiramisu = Dish("Tiramisu", Desserts);
    private static readonly MenuItem Cheesecake = Dish("Blueberry Cheesecake", Desserts);

    private readonly IRecommendationRepository _repository = Substitute.For<IRecommendationRepository>();
    private readonly IAiService _ai = Substitute.For<IAiService>();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public RecommendationServiceTests()
    {
        _repository.GetOrderHistoryAsync(CustomerId, RecommendationService.HistoryOrders, Arg.Any<CancellationToken>())
            .Returns(new CustomerOrderHistory(LatestOrderId, ["Classic Cheeseburger", "Classic Cheeseburger"]));
        _repository.GetAvailableDishesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => [Cheeseburger, Margherita, Pepperoni, Tiramisu, Cheesecake]);
        _repository.GetMostOrderedDishIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([Cheeseburger.Id, Margherita.Id, Pepperoni.Id, Tiramisu.Id]);
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldShowTheAiPicks_WhenTheAiAnswers()
    {
        AiSuggests("tiramisu", "Margherita ", "Blueberry Cheesecake");

        RecommendationsViewModel result = await NewService().GetForCustomerAsync(CustomerId);

        result.FromAi.ShouldBeTrue();
        result.Dishes.Select(d => d.Name).ShouldBe(["Tiramisu", "Margherita", "Blueberry Cheesecake"]);
        result.Dishes[1].CategoryName.ShouldBe("Pizza");
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldSendTheOrderedDishesAndTheMenuToTheAi()
    {
        AiSuggests("Tiramisu", "Margherita", "Pepperoni");

        await NewService().GetForCustomerAsync(CustomerId);

        await _ai.Received(1).SuggestDishesAsync(
            Arg.Is<IReadOnlyList<string>>(d => d.SequenceEqual(new[] { "Classic Cheeseburger", "Classic Cheeseburger" })),
            Arg.Is<IReadOnlyList<AiMenuDish>>(m => m.Count == 5 && m.Contains(new AiMenuDish("Tiramisu", "Desserts"))),
            RecommendationService.Count,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldShowTheMostOrderedDishes_WhenTheAiReturnsNothing()
    {
        AiSuggests();

        RecommendationsViewModel result = await NewService().GetForCustomerAsync(CustomerId);

        result.FromAi.ShouldBeFalse();
        result.Dishes.Select(d => d.Name).ShouldBe(["Classic Cheeseburger", "Margherita", "Pepperoni"]);
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldDropUnknownNamesAndFillUpWithTheMostOrderedDishes()
    {
        AiSuggests("Tiramisu", "Sushi Platter", "Classic Cheeseburger");

        RecommendationsViewModel result = await NewService().GetForCustomerAsync(CustomerId);

        result.FromAi.ShouldBeTrue();
        result.Dishes.Select(d => d.Name).ShouldBe(["Tiramisu", "Classic Cheeseburger", "Margherita"]);
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldNotAskTheAiAgain_WhenTheCustomerHasNoNewOrder()
    {
        AiSuggests("Tiramisu", "Margherita", "Pepperoni");
        RecommendationService service = NewService();

        await service.GetForCustomerAsync(CustomerId);
        RecommendationsViewModel second = await service.GetForCustomerAsync(CustomerId);

        second.Dishes.Select(d => d.Name).ShouldBe(["Tiramisu", "Margherita", "Pepperoni"]);
        await _ai.Received(1).SuggestDishesAsync(
            Arg.Any<IReadOnlyList<string>>(), Arg.Any<IReadOnlyList<AiMenuDish>>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldAskTheAiAgain_WhenTheCustomerPlacedANewOrder()
    {
        AiSuggests("Tiramisu", "Margherita", "Pepperoni");
        RecommendationService service = NewService();
        await service.GetForCustomerAsync(CustomerId);
        _repository.GetOrderHistoryAsync(CustomerId, RecommendationService.HistoryOrders, Arg.Any<CancellationToken>())
            .Returns(new CustomerOrderHistory(Guid.NewGuid(), ["Classic Cheeseburger", "Tiramisu"]));

        await service.GetForCustomerAsync(CustomerId);

        await _ai.Received(2).SuggestDishesAsync(
            Arg.Any<IReadOnlyList<string>>(), Arg.Any<IReadOnlyList<AiMenuDish>>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldHideACachedPick_WhenTheDishIsNoLongerAvailable()
    {
        AiSuggests("Tiramisu", "Margherita", "Pepperoni");
        RecommendationService service = NewService();
        await service.GetForCustomerAsync(CustomerId);
        _repository.GetAvailableDishesAsync(Arg.Any<CancellationToken>()).Returns(_ => [Cheeseburger, Margherita, Pepperoni]);

        RecommendationsViewModel result = await service.GetForCustomerAsync(CustomerId);

        result.Dishes.Select(d => d.Name).ShouldBe(["Margherita", "Pepperoni"]);
    }

    [Fact]
    public async Task GetForCustomerAsync_ShouldShowNothingAndNotAskTheAi_WhenTheCustomerHasNoOrders()
    {
        _repository.GetOrderHistoryAsync(CustomerId, RecommendationService.HistoryOrders, Arg.Any<CancellationToken>())
            .Returns(CustomerOrderHistory.Empty);

        RecommendationsViewModel result = await NewService().GetForCustomerAsync(CustomerId);

        result.Dishes.ShouldBeEmpty();
        result.FromAi.ShouldBeFalse();
        await _ai.DidNotReceiveWithAnyArgs().SuggestDishesAsync(default!, default!, default, default);
    }

    private RecommendationService NewService() =>
        new(_repository, _ai, _cache, NullLogger<RecommendationService>.Instance);

    private void AiSuggests(params string[] names) =>
        _ai.SuggestDishesAsync(
                Arg.Any<IReadOnlyList<string>>(), Arg.Any<IReadOnlyList<AiMenuDish>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(names);

    private static MenuItem Dish(string name, Category category) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Price = 9.50m,
        CategoryId = category.Id,
        Category = category,
        IsAvailable = true
    };
}
