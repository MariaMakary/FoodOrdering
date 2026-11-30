using System.Security.Cryptography;
using Admin.Web.Models.Identity;
using Admin.Web.Models.ViewModels;
using Microsoft.AspNetCore.Identity;

namespace Admin.Web.Services;

public class StaffService(UserManager<ApplicationUser> users, ILogger<StaffService> logger) : IStaffService
{
    private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lowercase = "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";

    public async Task<List<StaffListItemViewModel>> GetStaffAsync(Guid currentUserId)
    {
        var staff = new List<StaffListItemViewModel>();
        foreach (string role in AdminRoles.All)
        {
            foreach (ApplicationUser user in await users.GetUsersInRoleAsync(role))
            {
                staff.Add(new StaffListItemViewModel
                {
                    Id = user.Id,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email ?? string.Empty,
                    Role = role,
                    IsActive = user.IsActive,
                    IsCurrentUser = user.Id == currentUserId
                });
            }
        }

        return staff.OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToList();
    }

    public StaffFormViewModel NewForm() => new() { Role = AdminRoles.Staff, Roles = AdminRoles.All };

    public async Task<StaffFormViewModel?> GetFormAsync(Guid id, Guid currentUserId)
    {
        ApplicationUser? user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return null;
        }

        return new StaffFormViewModel
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email ?? string.Empty,
            Phone = user.PhoneNumber,
            Role = await RoleOfAsync(user) ?? string.Empty,
            IsActive = user.IsActive,
            IsCurrentUser = user.Id == currentUserId,
            Roles = AdminRoles.All
        };
    }

    public async Task<ServiceResult<Guid>> CreateAsync(StaffFormViewModel form)
    {
        if (!AdminRoles.All.Contains(form.Role))
        {
            return ServiceResult<Guid>.Failure(StaffErrors.UnknownRole);
        }

        if (string.IsNullOrEmpty(form.Password))
        {
            return ServiceResult<Guid>.Failure(StaffErrors.PasswordRequired);
        }

        string email = form.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
        {
            return ServiceResult<Guid>.Failure(StaffErrors.EmailTaken);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            IsActive = form.IsActive
        };
        CopyDetails(form, user);

        IdentityResult created = await users.CreateAsync(user, form.Password);
        if (!created.Succeeded)
        {
            return ServiceResult<Guid>.Failure(Failed(created));
        }

        IdentityResult addedToRole = await users.AddToRoleAsync(user, form.Role);
        if (!addedToRole.Succeeded)
        {
            await users.DeleteAsync(user);
            return ServiceResult<Guid>.Failure(Failed(addedToRole));
        }

        logger.LogInformation("Staff account {UserId} created with the {Role} role", user.Id, form.Role);
        return ServiceResult<Guid>.Success(user.Id);
    }

    public async Task<ServiceResult> UpdateAsync(StaffFormViewModel form, Guid currentUserId)
    {
        if (!AdminRoles.All.Contains(form.Role))
        {
            return ServiceResult.Failure(StaffErrors.UnknownRole);
        }

        ApplicationUser? user = await users.FindByIdAsync(form.Id.GetValueOrDefault().ToString());
        if (user is null)
        {
            return ServiceResult.Failure(StaffErrors.NotFound);
        }

        string? currentRole = await RoleOfAsync(user);
        bool isSelf = user.Id == currentUserId;
        if (isSelf && (!form.IsActive || form.Role != AdminRoles.Admin))
        {
            return ServiceResult.Failure(StaffErrors.CannotChangeYourself);
        }

        string email = form.Email.Trim();
        ApplicationUser? sameEmail = await users.FindByEmailAsync(email);
        if (sameEmail is not null && sameEmail.Id != user.Id)
        {
            return ServiceResult.Failure(StaffErrors.EmailTaken);
        }

        bool lostAccess = (user.IsActive && !form.IsActive) || currentRole != form.Role;
        user.Email = email;
        user.UserName = email;
        user.IsActive = form.IsActive;
        CopyDetails(form, user);

        IdentityResult updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return ServiceResult.Failure(Failed(updated));
        }

        if (currentRole != form.Role)
        {
            ServiceError? roleError = await ChangeRoleAsync(user, currentRole, form.Role);
            if (roleError is not null)
            {
                return ServiceResult.Failure(roleError);
            }
        }

        if (lostAccess)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        logger.LogInformation("Staff account {UserId} saved with the {Role} role, active {IsActive}", user.Id, form.Role, form.IsActive);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteAsync(Guid id, Guid currentUserId)
    {
        if (id == currentUserId)
        {
            return ServiceResult.Failure(StaffErrors.CannotChangeYourself);
        }

        ApplicationUser? user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return ServiceResult.Failure(StaffErrors.NotFound);
        }

        IdentityResult deleted = await users.DeleteAsync(user);
        if (!deleted.Succeeded)
        {
            return ServiceResult.Failure(Failed(deleted));
        }

        logger.LogInformation("Staff account {UserId} deleted", id);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<StaffPasswordResetViewModel>> ResetPasswordAsync(Guid id)
    {
        ApplicationUser? user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return ServiceResult<StaffPasswordResetViewModel>.Failure(StaffErrors.NotFound);
        }

        string temporaryPassword = NewTemporaryPassword();
        string token = await users.GeneratePasswordResetTokenAsync(user);
        IdentityResult reset = await users.ResetPasswordAsync(user, token, temporaryPassword);
        if (!reset.Succeeded)
        {
            return ServiceResult<StaffPasswordResetViewModel>.Failure(Failed(reset));
        }

        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);

        logger.LogInformation("Password of staff account {UserId} was reset by an Admin", user.Id);
        return ServiceResult<StaffPasswordResetViewModel>.Success(new StaffPasswordResetViewModel
        {
            Id = user.Id,
            Name = $"{user.FirstName} {user.LastName}".Trim(),
            Email = user.Email ?? string.Empty,
            TemporaryPassword = temporaryPassword
        });
    }

    private async Task<ServiceError?> ChangeRoleAsync(ApplicationUser user, string? currentRole, string newRole)
    {
        IList<string> oldRoles = await users.GetRolesAsync(user);
        if (oldRoles.Count > 0)
        {
            IdentityResult removed = await users.RemoveFromRolesAsync(user, oldRoles);
            if (!removed.Succeeded)
            {
                return Failed(removed);
            }
        }

        IdentityResult added = await users.AddToRoleAsync(user, newRole);
        if (!added.Succeeded)
        {
            return Failed(added);
        }

        logger.LogInformation("Staff account {UserId} moved from {OldRole} to {NewRole}", user.Id, currentRole, newRole);
        return null;
    }

    private async Task<string?> RoleOfAsync(ApplicationUser user) =>
        (await users.GetRolesAsync(user)).FirstOrDefault(AdminRoles.All.Contains);

    private static void CopyDetails(StaffFormViewModel form, ApplicationUser user)
    {
        user.FirstName = form.FirstName.Trim();
        user.LastName = form.LastName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
    }

    private static ServiceError Failed(IdentityResult result) =>
        StaffErrors.IdentityFailed(result.Errors.Select(e => e.Description));

    private static string NewTemporaryPassword()
    {
        char[] password =
        [
            .. RandomNumberGenerator.GetItems<char>(Uppercase, 4),
            .. RandomNumberGenerator.GetItems<char>(Lowercase, 4),
            .. RandomNumberGenerator.GetItems<char>(Digits, 4)
        ];
        RandomNumberGenerator.Shuffle(password.AsSpan());
        return new string(password);
    }
}
