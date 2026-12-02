using Client.Web.Models.Entities;
using Client.Web.Models.ViewModels;
using Client.Web.Repositories;
using Microsoft.Extensions.Caching.Memory;

namespace Client.Web.Services;

public class RecommendationService(
    IRecommendationRepository recommendations,
    IAiService ai,
    IMemoryCache cache,
    ILogger<RecommendationService> logger) : IRecommendationService
{
    public const int Count = 3;
    public const int HistoryOrders = 10;
    public static readonly TimeSpan AiPicksCacheTime = TimeSpan.FromHours(6);
    public static readonly TimeSpan FallbackCacheTime = TimeSpan.FromMinutes(5);

    public async Task<RecommendationsViewModel> GetForCustomerAsync(Guid customerId, CancellationToken ct = default)
    {
        CustomerOrderHistory history = await recommendations.GetOrderHistoryAsync(customerId, HistoryOrders, ct);
        if (history.LatestOrderId is null || history.DishNames.Count == 0)
        {
            return RecommendationsViewModel.None;
        }

        List<MenuItem> available = await recommendations.GetAvailableDishesAsync(ct);
        string key = CacheKey(customerId, history.LatestOrderId.Value);
        if (!cache.TryGetValue(key, out Picks? picks) || picks is null)
        {
            picks = await PickAsync(history, available, ct);
            cache.Set(key, picks, picks.FromAi ? AiPicksCacheTime : FallbackCacheTime);
        }

        Dictionary<Guid, MenuItem> byId = available.ToDictionary(d => d.Id);
        List<DishCardViewModel> dishes = picks.DishIds
            .Where(byId.ContainsKey)
            .Select(id => MenuService.ToDishCard(byId[id]))
            .ToList();

        return new RecommendationsViewModel { Dishes = dishes, FromAi = picks.FromAi && dishes.Count > 0 };
    }

    public static string CacheKey(Guid customerId, Guid latestOrderId) => $"recommendations:{customerId:N}:{latestOrderId:N}";

    private async Task<Picks> PickAsync(CustomerOrderHistory history, List<MenuItem> available, CancellationToken ct)
    {
        Dictionary<string, MenuItem> byName = available
            .GroupBy(d => d.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        List<AiMenuDish> menu = available.Select(d => new AiMenuDish(d.Name, d.Category.Name)).ToList();

        IReadOnlyList<string> names = await ai.SuggestDishesAsync(history.DishNames, menu, Count, ct);
        List<Guid> aiPicks = names
            .Select(n => byName.GetValueOrDefault(n.Trim()))
            .OfType<MenuItem>()
            .Select(d => d.Id)
            .Distinct()
            .Take(Count)
            .ToList();

        int unknown = names.Count - aiPicks.Count;
        if (unknown > 0)
        {
            logger.LogWarning("The AI suggested {Unknown} dish names that are not on the menu", unknown);
        }

        if (aiPicks.Count == Count)
        {
            return new Picks(aiPicks, FromAi: true);
        }

        List<Guid> popular = await recommendations.GetMostOrderedDishIdsAsync(Count * 2, ct);
        List<Guid> filled = aiPicks.Concat(popular.Except(aiPicks)).Take(Count).ToList();
        return new Picks(filled, FromAi: aiPicks.Count > 0);
    }

    private sealed record Picks(IReadOnlyList<Guid> DishIds, bool FromAi);
}
