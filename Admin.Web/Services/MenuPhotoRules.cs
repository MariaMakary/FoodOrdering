namespace Admin.Web.Services;

public static class MenuPhotoRules
{
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static async Task<ServiceResult<string>> GetExtensionAsync(IFormFile photo, long maxBytes, CancellationToken ct = default)
    {
        if (photo.Length > maxBytes)
        {
            return ServiceResult<string>.Failure(MenuErrors.PhotoTooLarge(maxBytes));
        }

        string nameExtension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        byte[] header = new byte[PngSignature.Length];
        await using Stream stream = photo.OpenReadStream();
        int read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        ReadOnlySpan<byte> start = header.AsSpan(0, read);

        if (start.StartsWith(JpegSignature) && nameExtension is ".jpg" or ".jpeg")
        {
            return ServiceResult<string>.Success(".jpg");
        }

        if (start.StartsWith(PngSignature) && nameExtension == ".png")
        {
            return ServiceResult<string>.Success(".png");
        }

        return ServiceResult<string>.Failure(MenuErrors.PhotoWrongType);
    }
}
