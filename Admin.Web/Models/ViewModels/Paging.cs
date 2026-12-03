namespace Admin.Web.Models.ViewModels;

public sealed record Paging(int Page, int TotalPages)
{
    public const int PageSize = 20;
    public const int LinkRadius = 2;

    public int Skip => (Page - 1) * PageSize;

    public static Paging Of(int requestedPage, int totalCount)
    {
        int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
        return new Paging(Math.Clamp(requestedPage, 1, Math.Max(totalPages, 1)), totalPages);
    }

    public IReadOnlyList<int?> Links()
    {
        var links = new List<int?>();
        for (int page = 1; page <= TotalPages; page++)
        {
            bool shown = page == 1 || page == TotalPages || Math.Abs(page - Page) <= LinkRadius;
            if (shown)
            {
                links.Add(page);
            }
            else if (links.Count > 0 && links[^1] is not null)
            {
                links.Add(null);
            }
        }

        return links;
    }
}
