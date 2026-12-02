namespace Admin.Web.Services;

public interface IMenuPhotoStorage
{
    Task<string> SaveAsync(IFormFile photo, string extension, CancellationToken ct = default);
    void Delete(string photoUrl);
}
