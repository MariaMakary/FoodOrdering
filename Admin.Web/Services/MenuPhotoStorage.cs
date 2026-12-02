namespace Admin.Web.Services;

public class MenuPhotoStorage(IWebHostEnvironment environment, ILogger<MenuPhotoStorage> logger) : IMenuPhotoStorage
{
    public const string UrlFolder = "/images/menu/";

    public async Task<string> SaveAsync(IFormFile photo, string extension, CancellationToken ct = default)
    {
        string folder = PhotoFolder();
        Directory.CreateDirectory(folder);
        string fileName = $"{Guid.NewGuid():N}{extension}";

        await using (FileStream file = new(Path.Combine(folder, fileName), FileMode.CreateNew))
        {
            await photo.CopyToAsync(file, ct);
        }

        return UrlFolder + fileName;
    }

    public void Delete(string photoUrl)
    {
        if (!photoUrl.StartsWith(UrlFolder, StringComparison.Ordinal))
        {
            return;
        }

        string fileName = Path.GetFileName(photoUrl);
        if (fileName != photoUrl[UrlFolder.Length..])
        {
            return;
        }

        try
        {
            File.Delete(Path.Combine(PhotoFolder(), fileName));
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Could not delete the old menu photo {PhotoUrl}", photoUrl);
        }
    }

    private string PhotoFolder() => Path.Combine(environment.WebRootPath, "images", "menu");
}
