using Admin.Web.Services;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.Services;

public class MenuPhotoRulesTests
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];

    [Theory]
    [InlineData("burger.jpg")]
    [InlineData("burger.JPEG")]
    public async Task GetExtensionAsync_ShouldAcceptAJpeg(string fileName)
    {
        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo(fileName, Jpeg), MaxBytes);

        result.Value.ShouldBe(".jpg");
    }

    [Fact]
    public async Task GetExtensionAsync_ShouldAcceptAPng()
    {
        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo("burger.png", Png), MaxBytes);

        result.Value.ShouldBe(".png");
    }

    [Theory]
    [InlineData("burger.gif")]
    [InlineData("burger.exe")]
    [InlineData("burger")]
    public async Task GetExtensionAsync_ShouldRefuseTheFile_WhenTheNameIsNotJpgOrPng(string fileName)
    {
        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo(fileName, Jpeg), MaxBytes);

        result.Error.ShouldBe(MenuErrors.PhotoWrongType);
    }

    [Fact]
    public async Task GetExtensionAsync_ShouldRefuseTheFile_WhenTheContentIsNotAnImage()
    {
        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo("burger.jpg", "MZ not a photo"u8.ToArray()), MaxBytes);

        result.Error.ShouldBe(MenuErrors.PhotoWrongType);
    }

    [Fact]
    public async Task GetExtensionAsync_ShouldRefuseTheFile_WhenTheContentDoesNotMatchTheName()
    {
        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo("burger.png", Jpeg), MaxBytes);

        result.Error.ShouldBe(MenuErrors.PhotoWrongType);
    }

    [Fact]
    public async Task GetExtensionAsync_ShouldRefuseTheFile_WhenItIsLargerThanTheLimit()
    {
        byte[] large = new byte[MaxBytes + 1];
        Jpeg.CopyTo(large, 0);

        ServiceResult<string> result = await MenuPhotoRules.GetExtensionAsync(Photo("burger.jpg", large), MaxBytes);

        result.Error.ShouldBe(MenuErrors.PhotoTooLarge(MaxBytes));
        result.Error!.Message.ShouldContain(PhotoSize.Text(MaxBytes));
    }

    private static FormFile Photo(string fileName, byte[] content) =>
        new(new MemoryStream(content), 0, content.Length, "Photo", fileName);
}
