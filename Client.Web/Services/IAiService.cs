namespace Client.Web.Services;

public interface IAiService
{
    Task<IReadOnlyList<string>> SuggestDishesAsync(
        IReadOnlyList<string> pastDishes,
        IReadOnlyList<AiMenuDish> menu,
        int count,
        CancellationToken ct = default);
}

public sealed record AiMenuDish(string Name, string Category);
