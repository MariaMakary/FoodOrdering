using Admin.Web.Models.ViewModels;

namespace Admin.Web.Services;

public interface IStaffService
{
    Task<List<StaffListItemViewModel>> GetStaffAsync(Guid currentUserId);
    StaffFormViewModel NewForm();
    Task<StaffFormViewModel?> GetFormAsync(Guid id, Guid currentUserId);
    Task<ServiceResult<Guid>> CreateAsync(StaffFormViewModel form);
    Task<ServiceResult> UpdateAsync(StaffFormViewModel form, Guid currentUserId);
    Task<ServiceResult> DeleteAsync(Guid id, Guid currentUserId);
    Task<ServiceResult<StaffPasswordResetViewModel>> ResetPasswordAsync(Guid id);
}
