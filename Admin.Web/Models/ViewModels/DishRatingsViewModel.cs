namespace Admin.Web.Models.ViewModels;

public class DishRatingsViewModel
{
    public const int LatestCommentsCount = 10;

    public Guid DishId { get; init; }
    public string DishName { get; init; } = string.Empty;
    public string? PhotoUrl { get; init; }
    public double? Average { get; init; }
    public int Count { get; init; }
    public IReadOnlyList<int> Distribution { get; init; } = new int[5];
    public IReadOnlyList<RatingRowViewModel> LatestComments { get; init; } = [];
    public string? AiSummary { get; init; }

    public bool HasRatings => Count > 0;
}
