using Admin.Web.Models.Entities;
using Admin.Web.Models.Enums;

namespace Admin.Web.Repositories;

public interface IMessageLogRepository
{
    Task<int> CountAsync(string? type, MessageDirection? direction, MessageLogStatus? status, CancellationToken ct = default);
    Task<List<MessageLog>> GetPageAsync(
        string? type,
        MessageDirection? direction,
        MessageLogStatus? status,
        int skip,
        int take,
        CancellationToken ct = default);
    Task<int> CountDeadLettersAsync(IReadOnlyCollection<string> queues, CancellationToken ct = default);
    Task<List<MessageLog>> GetDeadLetterPageAsync(IReadOnlyCollection<string> queues, int skip, int take, CancellationToken ct = default);
    Task<MessageLog?> GetByIdAsync(Guid id, CancellationToken ct = default);
    void Add(MessageLog row);
    Task SaveChangesAsync(CancellationToken ct = default);
}
