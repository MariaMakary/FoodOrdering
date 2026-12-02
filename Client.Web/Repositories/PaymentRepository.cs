using Client.Web.Data;
using Client.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Client.Web.Repositories;

public class PaymentRepository(ClientDbContext context) : IPaymentRepository
{
    public Task<Order?> GetOrderForPaymentAsync(Guid orderId, CancellationToken ct = default) =>
        context.Orders
            .AsSplitQuery()
            .Include(o => o.Items).ThenInclude(i => i.Extras)
            .Include(o => o.Payment)
            .Include(o => o.Customer)
            .SingleOrDefaultAsync(o => o.Id == orderId, ct);

    public void Add(Payment payment) => context.Payments.Add(payment);

    public void DiscardChanges() => context.ChangeTracker.Clear();

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);
}
