using System.Security.Claims;
using Admin.Web.Controllers;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NSubstitute;
using Shouldly;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace FoodOrdering.UnitTests.Admin.Controllers;

public class AccountControllerTests
{
    private readonly IAccountService _accounts = Substitute.For<IAccountService>();
    private readonly IUrlHelper _url = Substitute.For<IUrlHelper>();
    private readonly AccountController _controller;

    public AccountControllerTests()
    {
        _controller = new AccountController(_accounts)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = _url
        };
    }

    [Fact]
    public void Login_ShouldShowTheFormWithTheReturnUrl_WhenNobodyIsLoggedIn()
    {
        IActionResult result = _controller.Login("/Orders");

        ViewResult view = result.ShouldBeOfType<ViewResult>();
        view.Model.ShouldBeOfType<LoginViewModel>().ReturnUrl.ShouldBe("/Orders");
    }

    [Fact]
    public void Login_ShouldRedirectHome_WhenTheUserIsAlreadyLoggedIn()
    {
        _controller.ControllerContext.HttpContext.User =
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "staff@demo.com")], "Test"));

        IActionResult result = _controller.Login("/Orders");

        RedirectToActionResult redirect = result.ShouldBeOfType<RedirectToActionResult>();
        redirect.ActionName.ShouldBe(nameof(DashboardController.Index));
        redirect.ControllerName.ShouldBe("Dashboard");
    }

    [Fact]
    public async Task Login_ShouldGoBackToTheReturnUrl_WhenItIsLocal()
    {
        LoginViewModel model = NewLogin("/Orders/Board");
        _accounts.LoginAsync(model).Returns(SignInResult.Success);
        _url.IsLocalUrl("/Orders/Board").Returns(true);

        IActionResult result = await _controller.Login(model);

        result.ShouldBeOfType<LocalRedirectResult>().Url.ShouldBe("/Orders/Board");
    }

    [Fact]
    public async Task Login_ShouldRedirectHome_WhenTheReturnUrlIsNotLocal()
    {
        LoginViewModel model = NewLogin("https://evil.example.com");
        _accounts.LoginAsync(model).Returns(SignInResult.Success);
        _url.IsLocalUrl("https://evil.example.com").Returns(false);

        IActionResult result = await _controller.Login(model);

        RedirectToActionResult redirect = result.ShouldBeOfType<RedirectToActionResult>();
        redirect.ActionName.ShouldBe(nameof(DashboardController.Index));
        redirect.ControllerName.ShouldBe("Dashboard");
    }

    [Fact]
    public async Task Login_ShouldShowTheWrongCredentialsMessage_WhenThePasswordIsWrong()
    {
        await LoginShouldShowAsync(SignInResult.Failed, AccountController.WrongCredentialsMessage);
    }

    [Fact]
    public async Task Login_ShouldShowTheDisabledMessage_WhenTheAccountIsDisabled()
    {
        await LoginShouldShowAsync(SignInResult.NotAllowed, AccountController.DisabledMessage);
    }

    [Fact]
    public async Task Login_ShouldShowTheLockedOutMessage_WhenTheAccountIsLocked()
    {
        await LoginShouldShowAsync(SignInResult.LockedOut, AccountController.LockedOutMessage);
    }

    [Fact]
    public async Task Login_ShouldNotCallTheService_WhenTheFormIsInvalid()
    {
        LoginViewModel model = NewLogin(null);
        _controller.ModelState.AddModelError(nameof(LoginViewModel.Email), "The Email field is required.");

        IActionResult result = await _controller.Login(model);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(model);
        await _accounts.DidNotReceiveWithAnyArgs().LoginAsync(default!);
    }

    [Fact]
    public async Task Logout_ShouldSignOutAndGoToTheLoginPage()
    {
        IActionResult result = await _controller.Logout();

        await _accounts.Received(1).LogoutAsync();
        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(AccountController.Login));
    }

    private async Task LoginShouldShowAsync(SignInResult signIn, string message)
    {
        LoginViewModel model = NewLogin(null);
        _accounts.LoginAsync(model).Returns(signIn);

        IActionResult result = await _controller.Login(model);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(model);
        ModelStateEntry entry = _controller.ModelState[string.Empty].ShouldNotBeNull();
        entry.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(message);
    }

    private static LoginViewModel NewLogin(string? returnUrl) => new()
    {
        Email = "staff@demo.com",
        Password = "Demo1234",
        ReturnUrl = returnUrl
    };
}
