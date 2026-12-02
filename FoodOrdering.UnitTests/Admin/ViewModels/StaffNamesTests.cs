using Admin.Web.Models.ViewModels;
using Shouldly;

namespace FoodOrdering.UnitTests.Admin.ViewModels;

public class StaffNamesTests
{
    [Theory]
    [InlineData("Lina", "Haddad", "Lina Haddad")]
    [InlineData(" Lina ", " Haddad ", "Lina Haddad")]
    [InlineData("Lina", "", "Lina")]
    [InlineData("", "Haddad", "Haddad")]
    public void FullName_ShouldJoinTheFirstAndLastName(string firstName, string lastName, string fullName)
    {
        StaffNames.FullName(firstName, lastName, "lina@demo.com").ShouldBe(fullName);
    }

    [Fact]
    public void FullName_ShouldBeTheEmail_WhenTheAccountHasNoName()
    {
        StaffNames.FullName(" ", "", "lina@demo.com").ShouldBe("lina@demo.com");
    }

    [Theory]
    [InlineData("lina Haddad", "L")]
    [InlineData(" rami", "R")]
    [InlineData("", "?")]
    [InlineData("  ", "?")]
    public void Initial_ShouldBeTheFirstLetterInUpperCase(string name, string initial)
    {
        StaffNames.Initial(name).ShouldBe(initial);
    }
}
