using System.Globalization;
using Shared.Contracts.Formatting;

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

    public bool HasAiSummary => !string.IsNullOrWhiteSpace(AiSummary);

    public string Initial => DishName.Length == 0 ? "?" : DishName[..1].ToUpperInvariant();

    public string AverageText => Average?.ToString("0.0", CultureInfo.InvariantCulture) ?? "-";

    public string CountText => Plural.Count(Count, "rating");

    public IReadOnlyList<StarBarViewModel> StarBars =>
        Enumerable.Range(1, Distribution.Count)
            .Reverse()
            .Select(stars => new StarBarViewModel(stars, Distribution[stars - 1], PercentOf(Distribution[stars - 1])))
            .ToList();

    private int PercentOf(int ratings) =>
        Count == 0 ? 0 : (int)Math.Round(ratings * 100.0 / Count, MidpointRounding.AwayFromZero);
}

public record StarBarViewModel(int Stars, int Count, int Percent);
