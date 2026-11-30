using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Admin.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class StaffServiceTests
{
    private readonly UserManager<ApplicationUser> _users = Substitute.For<UserManager<ApplicationUser>>(
        Substitute.For<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
    private readonly StaffService _service;
    private readonly ApplicationUser _admin;

    public StaffServiceTests()
    {
        _service = new StaffService(_users, NullLogger<StaffService>.Instance);
        _admin = GivenUser("admin@demo.com", AdminRoles.Admin);
        _users.UpdateAsync(Arg.Any<ApplicationUser>()).Returns(IdentityResult.Success);
        _users.DeleteAsync(Arg.Any<ApplicationUser>()).Returns(IdentityResult.Success);
        _users.RemoveFromRolesAsync(Arg.Any<ApplicationUser>(), Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        _users.AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>()).Returns(IdentityResult.Success);
    }

    [Fact]
    public async Task DeleteAsync_ShouldRefuse_WhenTheAdminDeletesThemselves()
    {
        ServiceResult result = await _service.DeleteAsync(_admin.Id, _admin.Id);

        result.Error.ShouldBe(StaffErrors.CannotChangeYourself);
        await _users.DidNotReceive().DeleteAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task UpdateAsync_ShouldRefuse_WhenTheAdminDisablesThemselves()
    {
        StaffFormViewModel form = FormFor(_admin, AdminRoles.Admin);
        form.IsActive = false;

        ServiceResult result = await _service.UpdateAsync(form, _admin.Id);

        result.Error.ShouldBe(StaffErrors.CannotChangeYourself);
        _admin.IsActive.ShouldBeTrue();
        await _users.DidNotReceive().UpdateAsync(Arg.Any<ApplicationUser>());
    }

    [Theory]
    [InlineData(AdminRoles.Staff)]
    [InlineData(AdminRoles.Manager)]
    public async Task UpdateAsync_ShouldRefuse_WhenTheAdminDemotesThemselves(string newRole)
    {
        ServiceResult result = await _service.UpdateAsync(FormFor(_admin, newRole), _admin.Id);

        result.Error.ShouldBe(StaffErrors.CannotChangeYourself);
        await _users.DidNotReceive().RemoveFromRolesAsync(Arg.Any<ApplicationUser>(), Arg.Any<IEnumerable<string>>());
        await _users.DidNotReceive().AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task UpdateAsync_ShouldLetTheAdminChangeTheirOwnName()
    {
        StaffFormViewModel form = FormFor(_admin, AdminRoles.Admin);
        form.FirstName = "Joy";

        ServiceResult result = await _service.UpdateAsync(form, _admin.Id);

        result.Succeeded.ShouldBeTrue();
        _admin.FirstName.ShouldBe("Joy");
        await _users.DidNotReceive().UpdateSecurityStampAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task UpdateAsync_ShouldSignTheOtherPersonOut_WhenTheirAccountIsDisabled()
    {
        ApplicationUser staff = GivenUser("staff@demo.com", AdminRoles.Staff);
        StaffFormViewModel form = FormFor(staff, AdminRoles.Staff);
        form.IsActive = false;

        ServiceResult result = await _service.UpdateAsync(form, _admin.Id);

        result.Succeeded.ShouldBeTrue();
        staff.IsActive.ShouldBeFalse();
        await _users.Received(1).UpdateSecurityStampAsync(staff);
    }

    [Fact]
    public async Task UpdateAsync_ShouldSwapTheRoleAndSignThePersonOut_WhenTheirRoleChanges()
    {
        ApplicationUser staff = GivenUser("staff@demo.com", AdminRoles.Staff);

        ServiceResult result = await _service.UpdateAsync(FormFor(staff, AdminRoles.Manager), _admin.Id);

        result.Succeeded.ShouldBeTrue();
        await _users.Received(1).RemoveFromRolesAsync(staff, Arg.Is<IEnumerable<string>>(r => r.SequenceEqual(new[] { AdminRoles.Staff })));
        await _users.Received(1).AddToRoleAsync(staff, AdminRoles.Manager);
        await _users.Received(1).UpdateSecurityStampAsync(staff);
    }

    [Fact]
    public async Task UpdateAsync_ShouldRefuse_WhenTheRoleIsUnknown()
    {
        ApplicationUser staff = GivenUser("staff@demo.com", AdminRoles.Staff);

        ServiceResult result = await _service.UpdateAsync(FormFor(staff, "Owner"), _admin.Id);

        result.Error.ShouldBe(StaffErrors.UnknownRole);
    }

    [Fact]
    public async Task CreateAsync_ShouldRefuse_WhenThereIsNoPassword()
    {
        ServiceResult<Guid> result = await _service.CreateAsync(new StaffFormViewModel
        {
            FirstName = "Rana",
            LastName = "Khoury",
            Email = "rana@demo.com",
            Role = AdminRoles.Staff
        });

        result.Error.ShouldBe(StaffErrors.PasswordRequired);
        await _users.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    private ApplicationUser GivenUser(string email, string role)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = email, UserName = email, FirstName = "First", LastName = "Last" };
        _users.FindByIdAsync(user.Id.ToString()).Returns(user);
        _users.FindByEmailAsync(email).Returns(user);
        _users.GetRolesAsync(user).Returns([role]);
        return user;
    }

    private static StaffFormViewModel FormFor(ApplicationUser user, string role) => new()
    {
        Id = user.Id,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Email = user.Email!,
        Role = role,
        IsActive = user.IsActive
    };
}
