using System.Reflection;
using Admin.Web.Controllers;
using Admin.Web.Models.Enums;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class MessagesControllerTests
{
    private readonly IMessageLogService _messages = Substitute.For<IMessageLogService>();
    private readonly MessagesController _controller;

    public MessagesControllerTests()
    {
        _controller = new MessagesController(_messages)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
    }

    [Fact]
    public void MessagesController_ShouldOnlyLetAdminsIn()
    {
        typeof(MessagesController).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull()
            .Policy.ShouldBe(AdminPolicies.AdminOnly);
    }

    [Fact]
    public async Task Index_ShouldShowTheLogPageForTheChosenFilters()
    {
        var log = new MessageLogViewModel { Type = "OrderPlaced", Page = 2, DeadLetterCount = 3 };
        _messages.GetLogAsync("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, 2, Arg.Any<CancellationToken>())
            .Returns(log);

        IActionResult result = await _controller.Index("OrderPlaced", MessageDirection.In, MessageLogStatus.Failed, CancellationToken.None, page: 2);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(log);
    }

    [Fact]
    public async Task Index_ShouldAskForTheFirstPage_WhenNoPageIsGiven()
    {
        _messages.GetLogAsync(null, null, null, 1, Arg.Any<CancellationToken>()).Returns(new MessageLogViewModel());

        await _controller.Index(null, null, null, CancellationToken.None);

        await _messages.Received(1).GetLogAsync(null, null, null, 1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeadLetters_ShouldShowTheDeadLetterPage()
    {
        var deadLetters = new DeadLetterViewModel { BrokerAvailable = true, TotalCount = 1, Page = 1 };
        _messages.GetDeadLettersAsync(1, Arg.Any<CancellationToken>()).Returns(deadLetters);

        IActionResult result = await _controller.DeadLetters(CancellationToken.None);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(deadLetters);
    }

    [Fact]
    public async Task Requeue_ShouldReturnNotFound_WhenTheLogRowDoesNotExist()
    {
        Guid id = Guid.NewGuid();
        _messages.RequeueAsync(id, Arg.Any<CancellationToken>()).Returns(ServiceResult.Failure(MessageErrors.NotFound));

        IActionResult result = await _controller.Requeue(id, CancellationToken.None);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Requeue_ShouldGoBackToDeadLettersWithASuccessMessage()
    {
        Guid id = Guid.NewGuid();
        _messages.RequeueAsync(id, Arg.Any<CancellationToken>()).Returns(ServiceResult.Success());

        IActionResult result = await _controller.Requeue(id, CancellationToken.None);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(MessagesController.DeadLetters));
        _controller.TempData[TempDataKeys.Success].ShouldBe(MessagesController.RequeuedMessage);
    }

    [Fact]
    public async Task Requeue_ShouldGoBackToDeadLettersWithTheError_WhenItFails()
    {
        Guid id = Guid.NewGuid();
        _messages.RequeueAsync(id, Arg.Any<CancellationToken>()).Returns(ServiceResult.Failure(MessageErrors.NotInErrorQueue));

        await _controller.Requeue(id, CancellationToken.None);

        _controller.TempData[TempDataKeys.Error].ShouldBe(MessageErrors.NotInErrorQueue.Message);
    }
}
