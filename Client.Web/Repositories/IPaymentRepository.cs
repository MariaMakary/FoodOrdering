using Client.Web.Models.Entities;

namespace Client.Web.Repositories;

public interface IPaymentRepository
{
    Task<Order?> GetOrderForPaymentAsync(Guid orderId, CancellationToken ct = default);

    void Add(Payment payment);

    void DiscardChanges();

    Task SaveChangesAsync(CancellationToken ct = default);
}
