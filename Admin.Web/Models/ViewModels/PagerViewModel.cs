using System.Globalization;

namespace Admin.Web.Models.ViewModels;

public sealed record PagerViewModel(int Page, int TotalPages, string Action, Func<int, Dictionary<string, string>> RouteFor)
{
    public IReadOnlyList<int?> Links => new Paging(Page, TotalPages).Links();

    public static Dictionary<string, string> WithPage(Dictionary<string, string> route, int page)
    {
        route["page"] = page.ToString(CultureInfo.InvariantCulture);
        return route;
    }
}
