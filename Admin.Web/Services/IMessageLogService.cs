using Admin.Web.Models.Enums;
using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IMessageLogService
{
    Task<MessageLogViewModel> GetLogAsync(
        string? type,
        MessageDirection? direction,
        MessageLogStatus? status,
        int page,
        CancellationToken ct = default);
    Task<DeadLetterViewModel> GetDeadLettersAsync(int page, CancellationToken ct = default);
    Task<ServiceResult> RequeueAsync(Guid logId, CancellationToken ct = default);
}
