using System.Reflection;
using System.Security.Claims;
using Admin.Web.Controllers;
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

public class StaffControllerTests
{
    private readonly Guid _currentUserId = Guid.NewGuid();
    private readonly IStaffService _staff = Substitute.For<IStaffService>();
    private readonly StaffController _controller;

    public StaffControllerTests()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, _currentUserId.ToString())], "Test"))
        };
        _controller = new StaffController(_staff)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, Substitute.For<ITempDataProvider>())
        };
    }

    [Fact]
    public void StaffController_ShouldOnlyLetAdminsIn()
    {
        typeof(StaffController).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull()
            .Policy.ShouldBe(AdminPolicies.AdminOnly);
    }

    [Fact]
    public async Task Index_ShouldShowTheStaffListForTheSignedInAdmin()
    {
        List<StaffListItemViewModel> list = [new() { Id = _currentUserId, FirstName = "Rami", IsCurrentUser = true }];
        _staff.GetStaffAsync(_currentUserId).Returns(list);

        IActionResult result = await _controller.Index();

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(list);
    }

    [Fact]
    public void Create_ShouldShowAnEmptyForm()
    {
        var form = new StaffFormViewModel { Role = AdminRoles.Staff, Roles = AdminRoles.All };
        _staff.NewForm().Returns(form);

        IActionResult result = _controller.Create();

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(form);
    }

    [Fact]
    public async Task Create_ShouldShowTheFormAgainWithTheRoles_WhenTheFormIsInvalid()
    {
        var form = NewForm();
        _controller.ModelState.AddModelError(nameof(StaffFormViewModel.Email), "The Email field is required.");

        IActionResult result = await _controller.Create(form);

        var model = result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<StaffFormViewModel>();
        model.Roles.ShouldBe(AdminRoles.All);
        model.IsNew.ShouldBeTrue();
        await _staff.DidNotReceive().CreateAsync(Arg.Any<StaffFormViewModel>());
    }

    [Fact]
    public async Task Create_ShouldShowTheServiceError_WhenTheEmailIsTaken()
    {
        var form = NewForm();
        _staff.CreateAsync(form).Returns(ServiceResult<Guid>.Failure(StaffErrors.EmailTaken));

        IActionResult result = await _controller.Create(form);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(form);
        _controller.ModelState[string.Empty].ShouldNotBeNull()
            .Errors.ShouldContain(e => e.ErrorMessage == StaffErrors.EmailTaken.Message);
    }

    [Fact]
    public async Task Create_ShouldGoBackToTheListWithASuccessMessage_WhenTheAccountIsCreated()
    {
        var form = NewForm();
        form.Id = Guid.NewGuid();
        _staff.CreateAsync(form).Returns(ServiceResult<Guid>.Success(Guid.NewGuid()));

        IActionResult result = await _controller.Create(form);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(StaffController.Index));
        form.Id.ShouldBeNull();
        _controller.TempData[TempDataKeys.Success].ShouldBe("Lina can now log in as Staff.");
    }

    [Fact]
    public async Task Edit_ShouldReturnNotFound_WhenTheAccountDoesNotExist()
    {
        Guid id = Guid.NewGuid();
        _staff.GetFormAsync(id, _currentUserId).Returns((StaffFormViewModel?)null);

        IActionResult result = await _controller.Edit(id);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Edit_ShouldMarkTheFormAsTheAdminsOwn_WhenTheAdminEditsThemselves()
    {
        var form = NewForm();
        form.Password = "Ignored123";
        _controller.ModelState.AddModelError(nameof(StaffFormViewModel.FirstName), "The First name field is required.");

        IActionResult result = await _controller.Edit(_currentUserId, form);

        var model = result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<StaffFormViewModel>();
        model.IsCurrentUser.ShouldBeTrue();
        model.IsNew.ShouldBeFalse();
        model.Password.ShouldBeNull();
        await _staff.DidNotReceive().UpdateAsync(Arg.Any<StaffFormViewModel>(), Arg.Any<Guid>());
    }

    [Fact]
    public async Task Edit_ShouldIgnoreThePasswordField_WhenItIsTooShort()
    {
        Guid id = Guid.NewGuid();
        var form = NewForm();
        _controller.ModelState.AddModelError(nameof(StaffFormViewModel.Password), "The password must be at least 8 characters.");
        _staff.UpdateAsync(form, _currentUserId).Returns(ServiceResult.Success());

        IActionResult result = await _controller.Edit(id, form);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(StaffController.Index));
    }

    [Fact]
    public async Task Edit_ShouldShowTheServiceError_WhenTheAdminTriesToDemoteThemselves()
    {
        var form = NewForm();
        _staff.UpdateAsync(form, _currentUserId).Returns(ServiceResult.Failure(StaffErrors.CannotChangeYourself));

        IActionResult result = await _controller.Edit(_currentUserId, form);

        result.ShouldBeOfType<ViewResult>();
        _controller.ModelState[string.Empty].ShouldNotBeNull()
            .Errors.ShouldContain(e => e.ErrorMessage == StaffErrors.CannotChangeYourself.Message);
    }

    [Fact]
    public async Task Edit_ShouldReturnNotFound_WhenTheAccountWasDeletedMeanwhile()
    {
        var form = NewForm();
        _staff.UpdateAsync(form, _currentUserId).Returns(ServiceResult.Failure(StaffErrors.NotFound));

        IActionResult result = await _controller.Edit(Guid.NewGuid(), form);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Delete_ShouldShowTheConfirmation_WhenTheAccountExists()
    {
        Guid id = Guid.NewGuid();
        var form = NewForm();
        _staff.GetFormAsync(id, _currentUserId).Returns(form);

        IActionResult result = await _controller.Delete(id);

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeSameAs(form);
    }

    [Fact]
    public async Task DeleteConfirmed_ShouldGoBackToTheListWithTheError_WhenTheAdminDeletesThemselves()
    {
        _staff.DeleteAsync(_currentUserId, _currentUserId).Returns(ServiceResult.Failure(StaffErrors.CannotChangeYourself));

        IActionResult result = await _controller.DeleteConfirmed(_currentUserId);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(StaffController.Index));
        _controller.TempData[TempDataKeys.Error].ShouldBe(StaffErrors.CannotChangeYourself.Message);
    }

    [Fact]
    public async Task DeleteConfirmed_ShouldGoBackToTheListWithASuccessMessage_WhenTheAccountIsDeleted()
    {
        Guid id = Guid.NewGuid();
        _staff.DeleteAsync(id, _currentUserId).Returns(ServiceResult.Success());

        IActionResult result = await _controller.DeleteConfirmed(id);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(StaffController.Index));
        _controller.TempData[TempDataKeys.Success].ShouldBe("The account was deleted.");
    }

    [Fact]
    public async Task ResetPassword_ShouldShowTheTemporaryPasswordOnceWithoutCaching()
    {
        Guid id = Guid.NewGuid();
        var reset = new StaffPasswordResetViewModel { Id = id, Name = "Lina Haddad", TemporaryPassword = "Ab3dEf5hJk7m" };
        _staff.ResetPasswordAsync(id).Returns(ServiceResult<StaffPasswordResetViewModel>.Success(reset));

        IActionResult result = await _controller.ResetPassword(id);

        var view = result.ShouldBeOfType<ViewResult>();
        view.ViewName.ShouldBe("PasswordReset");
        view.Model.ShouldBeSameAs(reset);
        _controller.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        _controller.TempData.ContainsKey(TempDataKeys.Success).ShouldBeFalse();
    }

    [Fact]
    public async Task ResetPassword_ShouldReturnNotFound_WhenTheAccountDoesNotExist()
    {
        Guid id = Guid.NewGuid();
        _staff.ResetPasswordAsync(id).Returns(ServiceResult<StaffPasswordResetViewModel>.Failure(StaffErrors.NotFound));

        IActionResult result = await _controller.ResetPassword(id);

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task ResetPassword_ShouldGoBackToTheListWithTheError_WhenIdentityRefusesThePassword()
    {
        Guid id = Guid.NewGuid();
        ServiceError error = StaffErrors.IdentityFailed(["Passwords must have at least one digit."]);
        _staff.ResetPasswordAsync(id).Returns(ServiceResult<StaffPasswordResetViewModel>.Failure(error));

        IActionResult result = await _controller.ResetPassword(id);

        result.ShouldBeOfType<RedirectToActionResult>().ActionName.ShouldBe(nameof(StaffController.Index));
        _controller.TempData[TempDataKeys.Error].ShouldBe(error.Message);
    }

    private static StaffFormViewModel NewForm() => new()
    {
        FirstName = "Lina",
        LastName = "Haddad",
        Email = "lina@demo.com",
        Role = AdminRoles.Staff,
        IsActive = true,
        Password = "Welcome123"
    };
}
