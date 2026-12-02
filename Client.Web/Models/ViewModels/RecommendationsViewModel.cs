namespace Client.Web.Models.ViewModels;

public class RecommendationsViewModel
{
    public static readonly RecommendationsViewModel None = new();

    public IReadOnlyList<DishCardViewModel> Dishes { get; init; } = [];

    public bool FromAi { get; init; }
}
