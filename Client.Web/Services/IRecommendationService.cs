using Client.Web.Models.ViewModels;

namespace Client.Web.Services;

public interface IRecommendationService
{
    Task<RecommendationsViewModel> GetForCustomerAsync(Guid customerId, CancellationToken ct = default);
}
