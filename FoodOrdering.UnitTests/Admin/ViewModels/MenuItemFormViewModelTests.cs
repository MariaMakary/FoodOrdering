using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class MenuItemFormViewModelTests
{
    [Theory]
    [InlineData(2 * 1024 * 1024, "2 MB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    [InlineData(512 * 1024, "512 KB")]
    [InlineData(1536 * 1024, "1536 KB")]
    public void MaxPhotoText_ShouldShowTheLimitInMegabytesOrKilobytes(long maxBytes, string text)
    {
        new MenuItemFormViewModel { MaxPhotoBytes = maxBytes }.MaxPhotoText.ShouldBe(text);
    }
}
