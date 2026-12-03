using System.Globalization;
using System.Text;
using Admin.Web.Models.Dtos;
using Admin.Web.Reports.Pdf;
using Admin.Web.Services;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Reports;

public class ReportDocumentTests
{
    private static readonly DateOnly First = new(2026, 11, 1);
    private static readonly DateOnly Last = new(2026, 11, 30);
    private static readonly DateTime GeneratedAt = new(2026, 12, 2, 14, 5, 0);

    public ReportDocumentTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public void SummaryRows_ShouldListTheFiveNumbersFormatted()
    {
        ReportDataDto report = Report(new ReportSummaryDto
        {
            TotalOrders = 1234,
            Revenue = 4567.5m,
            AverageOrderValue = 18.25m,
            AveragePrepMinutes = 14.46,
            CancellationRate = 0.0825
        });

        IReadOnlyList<string[]> rows = ReportDocument.SummaryRows(report);

        rows.Select(r => r[0]).ShouldBe(
            ["Total orders", Revenue.Title, "Average order value", "Average prep time", "Cancellation rate"]);
        rows.Select(r => r[1]).ShouldBe(["1,234", "$4,567.50", "$18.25", "14.5 min", "8.3%"]);
    }

    [Fact]
    public void SummaryRows_ShouldShowADash_WhenNoOrderWasPrepared()
    {
        ReportDataDto report = Report(new ReportSummaryDto { AveragePrepMinutes = null });

        ReportDocument.SummaryRows(report).Single(r => r[0] == "Average prep time")[1].ShouldBe("-");
    }

    [Fact]
    public void DayRows_ShouldPutEachDaysOrdersAndRevenueOnOneRow()
    {
        ReportDataDto report = new ReportDataDto
        {
            From = First,
            To = Last,
            OrdersPerDay = new ChartSeriesDto<int> { Labels = ["2026-11-01", "2026-11-02"], Values = [3, 0] },
            RevenuePerDay = new ChartSeriesDto<decimal> { Labels = ["2026-11-01", "2026-11-02"], Values = [42.5m, 0m] }
        };

        IReadOnlyList<string[]> rows = ReportDocument.DayRows(report);

        rows.Count.ShouldBe(2);
        rows[0].ShouldBe(["2026-11-01", "3", "$42.50"]);
        rows[1].ShouldBe(["2026-11-02", "0", "$0.00"]);
    }

    [Fact]
    public void DishRows_ShouldNumberTheDishesInOrder()
    {
        ReportDataDto report = new ReportDataDto
        {
            From = First,
            To = Last,
            TopDishes = new ChartSeriesDto<int> { Labels = ["Chicken Burger", "Fattoush"], Values = [40, 12] }
        };

        IReadOnlyList<string[]> rows = ReportDocument.DishRows(report);

        rows[0].ShouldBe(["1", "Chicken Burger", "40"]);
        rows[1].ShouldBe(["2", "Fattoush", "12"]);
    }

    [Fact]
    public void StatusRows_ShouldSkipEmptyStatusesAndUseReadableTitles()
    {
        ReportDataDto report = new ReportDataDto
        {
            From = First,
            To = Last,
            OrdersByStatus = new ChartSeriesDto<int>
            {
                Labels = ["Placed", "OutForDelivery", "Delivered", "Cancelled"],
                Values = [0, 2, 9, 1]
            }
        };

        IReadOnlyList<string[]> rows = ReportDocument.StatusRows(report);

        rows.Select(r => r[0]).ShouldBe(["Out for delivery", "Delivered", "Cancelled"]);
        rows.Select(r => r[1]).ShouldBe(["2", "9", "1"]);
    }

    [Fact]
    public void Header_ShouldShowTheRangeAndWhenTheReportWasMade()
    {
        var document = new ReportDocument(Report(new ReportSummaryDto()), GeneratedAt);

        document.RangeLine.ShouldBe("2026-11-01 to 2026-11-30 · 30 days");
        document.GeneratedLine.ShouldBe("Generated 2026-12-02 14:05 (restaurant time)");
    }

    [Fact]
    public void GetMetadata_ShouldNameTheReportAndItsRange()
    {
        var document = new ReportDocument(Report(new ReportSummaryDto()), GeneratedAt);

        document.GetMetadata().Title.ShouldBe("Wasel Sales report 2026-11-01 to 2026-11-30");
    }

    [Fact]
    public void GeneratePdf_ShouldMakeOneA4Page_WhenTheRangeIsShort()
    {
        var document = new ReportDocument(Report(new ReportSummaryDto { TotalOrders = 2 }), GeneratedAt);

        byte[] pdf = document.GeneratePdf();

        Encoding.ASCII.GetString(pdf, 0, 5).ShouldBe("%PDF-");
        document.GenerateImages(new ImageGenerationSettings { RasterDpi = 18 }).Count().ShouldBe(1);
    }

    [Fact]
    public void GeneratePdf_ShouldFlowOntoMorePages_WhenTheRangeHasManyDays()
    {
        DateOnly from = new(2026, 1, 1);
        List<string> days = Enumerable.Range(0, 120).Select(i => from.AddDays(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList();
        ReportDataDto report = new()
        {
            From = from,
            To = from.AddDays(119),
            OrdersPerDay = new ChartSeriesDto<int> { Labels = days, Values = days.Select(_ => 5).ToList() },
            RevenuePerDay = new ChartSeriesDto<decimal> { Labels = days, Values = days.Select(_ => 50m).ToList() }
        };

        int pages = new ReportDocument(report, GeneratedAt).GenerateImages(new ImageGenerationSettings { RasterDpi = 18 }).Count();

        pages.ShouldBeGreaterThan(1);
    }

    private static ReportDataDto Report(ReportSummaryDto summary) => new()
    {
        From = First,
        To = Last,
        Summary = summary
    };
}
