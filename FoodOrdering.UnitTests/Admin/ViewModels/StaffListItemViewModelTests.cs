using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class StaffListItemViewModelTests
{
    [Fact]
    public void FullName_ShouldJoinTheFirstAndLastName()
    {
        new StaffListItemViewModel { FirstName = "rami", LastName = "Khoury", Email = "rami@demo.com" }
            .FullName.ShouldBe("rami Khoury");
    }

    [Fact]
    public void Initial_ShouldBeTheFirstLetterOfTheNameInUpperCase()
    {
        new StaffListItemViewModel { FirstName = "rami", LastName = "Khoury", Email = "rami@demo.com" }
            .Initial.ShouldBe("R");
    }

    [Fact]
    public void Initial_ShouldComeFromTheEmail_WhenTheAccountHasNoName()
    {
        new StaffListItemViewModel { Email = "staff@demo.com" }.Initial.ShouldBe("S");
    }
}
