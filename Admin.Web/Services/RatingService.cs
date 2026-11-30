using Admin.Web.Models.Entities;
using Admin.Web.Models.ViewModels;
using Admin.Web.Repositories;
using Microsoft.AspNetCore.Mvc.Rendering;
using Shared.Contracts.Messages;

namespace Admin.Web.Services;

public class RatingService(IRatingRepository ratings, ILogger<RatingService> logger) : IRatingService
{
    public const int MinStars = 1;
    public const int MaxStars = 5;

    public async Task<RatingsListViewModel> GetRatingsAsync(Guid? dishId, int? stars, int page, CancellationToken ct = default)
    {
        int? validStars = stars is >= MinStars and <= MaxStars ? stars : null;
        int totalCount = await ratings.CountAsync(dishId, validStars, ct);
        int totalPages = (int)Math.Ceiling(totalCount / (double)RatingsListViewModel.PageSize);
        int currentPage = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        List<Rating> rows = totalCount == 0
            ? []
            : await ratings.GetPageAsync(
                dishId,
                validStars,
                (currentPage - 1) * RatingsListViewModel.PageSize,
                RatingsListViewModel.PageSize,
                ct);
        List<MenuItem> dishes = await ratings.GetRatedDishesAsync(ct);

        return new RatingsListViewModel
        {
            DishId = dishId,
            Stars = validStars,
            Page = currentPage,
            TotalPages = totalPages,
            TotalCount = totalCount,
            Rows = rows.Select(ToRow).ToList(),
            Dishes = dishes.Select(d => new SelectListItem(d.Name, d.Id.ToString(), d.Id == dishId)).ToList()
        };
    }

    public async Task<DishRatingsViewModel?> GetDishRatingsAsync(Guid dishId, CancellationToken ct = default)
    {
        MenuItem? dish = await ratings.GetDishAsync(dishId, ct);
        if (dish is null)
        {
            return null;
        }

        Dictionary<int, int> byStars = await ratings.CountByStarsAsync(dishId, ct);
        int[] distribution = Enumerable.Range(MinStars, MaxStars).Select(s => byStars.GetValueOrDefault(s)).ToArray();
        int count = distribution.Sum();
        double? average = count == 0
            ? null
            : Math.Round(distribution.Select((n, i) => n * (i + MinStars)).Sum() / (double)count, 1);
        List<Rating> comments = await ratings.GetLatestCommentsAsync(dishId, DishRatingsViewModel.LatestCommentsCount, ct);

        return new DishRatingsViewModel
        {
            DishId = dish.Id,
            DishName = dish.Name,
            PhotoUrl = dish.PhotoUrl,
            Average = average,
            Count = count,
            Distribution = distribution,
            LatestComments = comments.Select(ToRow).ToList()
        };
    }

    private static RatingRowViewModel ToRow(Rating rating) => new()
    {
        DishId = rating.MenuItemId,
        DishName = rating.MenuItem.Name,
        Stars = rating.Stars,
        Comment = rating.Comment,
        CustomerName = rating.CustomerName,
        RatedAt = rating.RatedAt
    };

    public async Task SaveRatingAsync(DishRated message, CancellationToken ct = default)
    {
        if (!await ratings.OrderExistsAsync(message.OrderId, ct))
        {
            throw new OrderNotReceivedException(message.OrderId, nameof(DishRated));
        }

        if (await ratings.ExistsAsync(message.RatingId, ct))
        {
            logger.LogInformation("Rating {RatingId} is already saved, ignoring the DishRated message", message.RatingId);
            return;
        }

        if (await ratings.ExistsForDishAsync(message.OrderId, message.MenuItemId, ct))
        {
            logger.LogWarning(
                "Menu item {MenuItemId} of order {OrderId} is already rated, ignoring the DishRated message for rating {RatingId}",
                message.MenuItemId, message.OrderId, message.RatingId);
            return;
        }

        ratings.Add(new Rating
        {
            Id = message.RatingId,
            OrderId = message.OrderId,
            MenuItemId = message.MenuItemId,
            CustomerName = message.CustomerName,
            Stars = message.Stars,
            Comment = message.Comment,
            RatedAt = message.RatedAt
        });

        await ratings.SaveChangesAsync(ct);

        logger.LogInformation("Rating {RatingId} of {Stars} stars saved for menu item {MenuItemId} of order {OrderId}",
            message.RatingId, message.Stars, message.MenuItemId, message.OrderId);
    }
}
