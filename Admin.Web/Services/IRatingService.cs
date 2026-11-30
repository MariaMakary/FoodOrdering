using Admin.Web.Models.ViewModels;
using Shared.Contracts.Messages;

namespace Admin.Web.Services;

public interface IRatingService
{
    Task SaveRatingAsync(DishRated message, CancellationToken ct = default);
    Task<RatingsListViewModel> GetRatingsAsync(Guid? dishId, int? stars, int page, CancellationToken ct = default);
    Task<DishRatingsViewModel?> GetDishRatingsAsync(Guid dishId, CancellationToken ct = default);
}
