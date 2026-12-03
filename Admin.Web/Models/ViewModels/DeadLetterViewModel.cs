namespace Admin.Web.Models.ViewModels;

public class DeadLetterViewModel
{
    public bool BrokerAvailable { get; init; }
    public IReadOnlyList<ErrorQueueViewModel> Queues { get; init; } = [];
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public IReadOnlyList<DeadLetterRowViewModel> Rows { get; init; } = [];

    public PagerViewModel Pager => new(Page, TotalPages, "DeadLetters", page => PagerViewModel.WithPage([], page));
}

public record ErrorQueueViewModel(string OriginalQueue, string ErrorQueue, uint? Waiting);

public class DeadLetterRowViewModel
{
    public Guid LogId { get; init; }
    public Guid MessageId { get; init; }
    public string Type { get; init; } = string.Empty;
    public string OriginalQueue { get; init; } = string.Empty;
    public string? Error { get; init; }
    public DateTime FailedAt { get; init; }
}
