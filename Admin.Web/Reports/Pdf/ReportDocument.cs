using System.Globalization;
using Admin.Web.Models.Dtos;
using Admin.Web.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Shared.Contracts.Enums;
using Shared.Contracts.Formatting;

namespace Admin.Web.Reports.Pdf;

public class ReportDocument(ReportDataDto report, DateTime generatedAtLocal) : IDocument
{
    public const string RestaurantName = "Wasel";
    public const string Title = "Sales report";

    private const string BrandColor = "#015D47";
    private const string LineColor = "#DDD8CC";
    private const string MutedColor = "#6E685C";

    public string RangeLine => ReportFormat.Range(report.From, report.To) + " · " + ReportFormat.DayCount(report.From, report.To);

    public string GeneratedLine => "Generated " + generatedAtLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " (restaurant time)";

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{RestaurantName} {Title} {ReportFormat.Range(report.From, report.To)}",
        Author = RestaurantName,
        Subject = Title
    };

    public DocumentSettings GetSettings() => DocumentSettings.Default;

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4.Portrait());
            page.Margin(40);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(text => text.FontSize(10).FontColor(Colors.Black));

            page.Header().Element(ComposeHeader);
            page.Content().PaddingTop(18).Column(content =>
            {
                content.Spacing(22);
                content.Item().Element(c => Section(c, "Summary", [new("Measure", 3, false), new("Value", 2, true)], SummaryRows(report)));
                content.Item().Element(c => Section(c, "Orders per day", [new("Day", 3, false), new("Orders", 2, true), new("Revenue", 2, true)], DayRows(report)));
                content.Item().Element(c => Section(c, "Top 10 dishes", [new("#", 0.5f, false), new("Dish", 4, false), new("Quantity sold", 2, true)], DishRows(report)));
                content.Item().Element(c => Section(c, "How orders ended", [new("Status", 3, false), new("Orders", 2, true)], StatusRows(report)));
            });
            page.Footer().Element(ComposeFooter);
        });
    }

    public static IReadOnlyList<string[]> SummaryRows(ReportDataDto report)
    {
        ReportSummaryDto summary = report.Summary;
        return
        [
            ["Total orders", ReportFormat.Count(summary.TotalOrders)],
            ["Revenue (paid, delivered orders)", Money.Format(summary.Revenue)],
            ["Average order value", Money.Format(summary.AverageOrderValue)],
            ["Average prep time", ReportFormat.Minutes(summary.AveragePrepMinutes)],
            ["Cancellation rate", ReportFormat.Percent(summary.CancellationRate)]
        ];
    }

    public static IReadOnlyList<string[]> DayRows(ReportDataDto report) =>
        report.OrdersPerDay.Labels
            .Select((day, i) => new[]
            {
                day,
                ReportFormat.Count(report.OrdersPerDay.Values[i]),
                Money.Format(i < report.RevenuePerDay.Values.Count ? report.RevenuePerDay.Values[i] : 0m)
            })
            .ToList();

    public static IReadOnlyList<string[]> DishRows(ReportDataDto report) =>
        report.TopDishes.Labels
            .Zip(report.TopDishes.Values)
            .Select((dish, i) => new[] { (i + 1).ToString(CultureInfo.InvariantCulture), dish.First, ReportFormat.Count(dish.Second) })
            .ToList();

    public static IReadOnlyList<string[]> StatusRows(ReportDataDto report) =>
        report.OrdersByStatus.Labels
            .Zip(report.OrdersByStatus.Values)
            .Where(status => status.Second > 0)
            .Select(status => new[] { StatusTitle(status.First), ReportFormat.Count(status.Second) })
            .ToList();

    private static string StatusTitle(string status) =>
        Enum.TryParse(status, out OrderStatus parsed) ? OrderCards.TitleOf(parsed) : status;

    private void ComposeHeader(IContainer container)
    {
        container.BorderBottom(1.5f).BorderColor(BrandColor).PaddingBottom(10).Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text(RestaurantName).FontSize(20).Bold().FontColor(BrandColor);
                left.Item().Text(Title).FontSize(14).Bold();
            });
            row.RelativeItem().AlignRight().AlignBottom().Column(right =>
            {
                right.Item().AlignRight().Text(RangeLine).Bold();
                right.Item().AlignRight().Text(GeneratedLine).FontColor(MutedColor);
            });
        });
    }

    private void ComposeFooter(IContainer container)
    {
        container.BorderTop(0.5f).BorderColor(LineColor).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text($"{RestaurantName} · {Title} · {ReportFormat.Range(report.From, report.To)}").FontSize(8).FontColor(MutedColor);
            row.AutoItem().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(8).FontColor(MutedColor));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        });
    }

    private static void Section(IContainer container, string title, Column[] columns, IReadOnlyList<string[]> rows)
    {
        container.Column(section =>
        {
            section.Spacing(6);
            section.Item().Text(title).FontSize(12).Bold();

            if (rows.Count == 0)
            {
                section.Item().Text("No orders in this period.").FontColor(MutedColor);
                return;
            }

            section.Item().Table(table =>
            {
                table.ColumnsDefinition(definition =>
                {
                    foreach (Column column in columns)
                    {
                        definition.RelativeColumn(column.Width);
                    }
                });

                table.Header(header =>
                {
                    foreach (Column column in columns)
                    {
                        Align(header.Cell().BorderBottom(1).BorderColor(Colors.Black).PaddingVertical(4), column).Text(column.Header).Bold();
                    }
                });

                foreach (string[] row in rows)
                {
                    for (int i = 0; i < columns.Length; i++)
                    {
                        Align(table.Cell().BorderBottom(0.5f).BorderColor(LineColor).PaddingVertical(3), columns[i]).Text(row[i]);
                    }
                }
            });
        });
    }

    private static IContainer Align(IContainer cell, Column column) => column.IsNumber ? cell.AlignRight() : cell;

    private sealed record Column(string Header, float Width, bool IsNumber);
}
