using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class StaffFormViewModelTests
{
    [Fact]
    public void IsNew_ShouldBeTrue_WhenTheFormHasNoId()
    {
        new StaffFormViewModel().IsNew.ShouldBeTrue();
    }

    [Fact]
    public void IsNew_ShouldBeFalse_WhenTheFormHasAnId()
    {
        new StaffFormViewModel { Id = Guid.NewGuid() }.IsNew.ShouldBeFalse();
    }

    [Fact]
    public void FullName_ShouldBeTheEmail_WhenTheNameIsBlank()
    {
        new StaffFormViewModel { FirstName = " ", Email = "staff@demo.com" }.FullName.ShouldBe("staff@demo.com");
    }
}
