using Admin.Web.Models.Enums;
using Admin.Web.Services;
using Shared.Contracts.Formatting;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class MessageLogTextsTests
{
    [Fact]
    public void ShortIdOf_ShouldReturnTheFirstEightCharacters()
    {
        Guid messageId = Guid.Parse("3f4e5d6c-1a2b-4c3d-9e8f-7a6b5c4d5e6f");

        MessageLogTexts.ShortIdOf(messageId).ShouldBe("3f4e5d6c");
    }

    [Fact]
    public void ShortIdOf_ShouldBeTheStartOfTheFullId()
    {
        Guid messageId = Guid.NewGuid();

        string shortId = MessageLogTexts.ShortIdOf(messageId);

        shortId.Length.ShouldBe(MessageLogTexts.ShortIdLength);
        messageId.ToString().ShouldStartWith(shortId);
    }

    [Theory]
    [InlineData(MessageDirection.Out, "→", "Out")]
    [InlineData(MessageDirection.In, "←", "In")]
    public void ArrowOf_ShouldPointTheWayTheMessageWent(MessageDirection direction, string arrow, string title)
    {
        MessageLogTexts.ArrowOf(direction).ShouldBe(arrow);
        MessageLogTexts.DirectionTitleOf(direction).ShouldBe(title);
    }

    [Theory]
    [InlineData(MessageLogStatus.Received, "Received")]
    [InlineData(MessageLogStatus.Processed, "Processed")]
    [InlineData(MessageLogStatus.Published, "Published")]
    [InlineData(MessageLogStatus.Failed, "Failed")]
    [InlineData(MessageLogStatus.DuplicateSkipped, "Duplicate skipped")]
    [InlineData(MessageLogStatus.Requeued, "Requeued")]
    public void StatusTitleOf_ShouldReturnAReadableWord(MessageLogStatus status, string title)
    {
        MessageLogTexts.StatusTitleOf(status).ShouldBe(title);
    }

    [Fact]
    public void StatusTitleOf_ShouldHaveATitleForEveryStatus()
    {
        foreach (MessageLogStatus status in Enum.GetValues<MessageLogStatus>())
        {
            MessageLogTexts.StatusTitleOf(status).ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void TimeOf_ShouldShowTheDayMonthAndTimeToTheSecond()
    {
        DateTime utc = new(2026, 11, 30, 20, 41, 5, DateTimeKind.Utc);

        MessageLogTexts.TimeOf(utc, RestaurantTime.FromId("Asia/Beirut")).ShouldBe("30 Nov · 22:41:05");
    }
}
