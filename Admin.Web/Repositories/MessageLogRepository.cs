using Admin.Web.Data;
using Admin.Web.Models.Entities;
using Admin.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Admin.Web.Repositories;

public class MessageLogRepository(AdminDbContext context) : IMessageLogRepository
{
    public Task<int> CountAsync(string? type, MessageDirection? direction, MessageLogStatus? status, CancellationToken ct = default) =>
        Filtered(type, direction, status).CountAsync(ct);

    public Task<List<MessageLog>> GetPageAsync(
        string? type,
        MessageDirection? direction,
        MessageLogStatus? status,
        int skip,
        int take,
        CancellationToken ct = default) =>
        Filtered(type, direction, status)
            .OrderByDescending(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

    public Task<int> CountDeadLettersAsync(IReadOnlyCollection<string> queues, CancellationToken ct = default) =>
        DeadLetters(queues).CountAsync(ct);

    public Task<List<MessageLog>> GetDeadLetterPageAsync(IReadOnlyCollection<string> queues, int skip, int take, CancellationToken ct = default) =>
        DeadLetters(queues)
            .OrderByDescending(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

    public Task<MessageLog?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        context.MessageLogs.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct);

    public void Add(MessageLog row) => context.MessageLogs.Add(row);

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    private IQueryable<MessageLog> Filtered(string? type, MessageDirection? direction, MessageLogStatus? status)
    {
        IQueryable<MessageLog> query = context.MessageLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(m => m.Type == type);
        }

        if (direction is not null)
        {
            query = query.Where(m => m.Direction == direction);
        }

        if (status is not null)
        {
            query = query.Where(m => m.Status == status);
        }

        return query;
    }

    private IQueryable<MessageLog> DeadLetters(IReadOnlyCollection<string> queues) =>
        context.MessageLogs
            .AsNoTracking()
            .Where(m => m.Direction == MessageDirection.In
                && m.Status == MessageLogStatus.Failed
                && queues.Contains(m.Queue)
                && !context.MessageLogs.Any(later => later.MessageId == m.MessageId
                    && later.Status == MessageLogStatus.Requeued
                    && later.CreatedAt > m.CreatedAt));
}
