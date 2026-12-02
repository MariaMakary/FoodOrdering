using Shared.Contracts.Seed;
using Shouldly;

namespace FoodOrdering.UnitTests.Contracts;

public class DemoMenuTests
{
    [Fact]
    public void Dishes_ShouldFillEveryCategory()
    {
        DemoMenu.Categories.Count.ShouldBe(6);
        DemoMenu.Dishes.Count.ShouldBeInRange(25, 30);
        DemoMenu.Categories.ShouldAllBe(c => DemoMenu.Dishes.Any(d => d.CategoryId == c.Id));
        DemoMenu.Dishes.ShouldAllBe(d => DemoMenu.Categories.Any(c => c.Id == d.CategoryId));
    }

    [Fact]
    public void Dishes_ShouldHaveUniqueIdsAndNames()
    {
        Guid[] ids = DemoMenu.Categories.Select(c => c.Id)
            .Concat(DemoMenu.Dishes.Select(d => d.Id))
            .Concat(DemoMenu.Dishes.SelectMany(d => d.Extras).Select(e => e.Id))
            .Concat(DemoMenu.Customers.Select(c => c.Id))
            .ToArray();

        ids.Distinct().Count().ShouldBe(ids.Length);
        DemoMenu.Dishes.Select(d => d.Name).Distinct().Count().ShouldBe(DemoMenu.Dishes.Count);
        DemoMenu.Dishes.ShouldAllBe(d => d.Price > 0 && d.Extras.All(e => e.Price > 0));
    }

    [Fact]
    public void Dishes_ShouldHaveAPhotoFileInTheAdminApp()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "TestData", "demo-photos");

        foreach (DemoDish dish in DemoMenu.Dishes)
        {
            dish.PhotoFile.ShouldStartWith(DemoMenu.PhotoFolder);
            File.Exists(Path.Combine(folder, Path.GetFileName(dish.PhotoFile))).ShouldBeTrue($"{dish.PhotoFile} is missing");
        }
    }

    [Fact]
    public void Customers_ShouldUseTheDemoEmails()
    {
        DemoMenu.Customers.Select(c => c.Email).ShouldBe(Enumerable.Range(1, 5).Select(DemoMenu.CustomerEmail));
        DemoMenu.Customers.ShouldAllBe(c => c.FirstName.Length > 0 && c.LastName.Length > 0 && c.Address.Length > 0);
    }

    [Fact]
    public void Ids_ShouldStayTheSameEveryRun()
    {
        DemoSeedIds.Dish("margherita").ShouldBe(DemoSeedIds.Dish("margherita"));
        DemoSeedIds.Dish("margherita").ShouldNotBe(DemoSeedIds.Dish("pepperoni"));
        DemoSeedIds.Order(1000).ShouldNotBe(DemoSeedIds.Customer(1000));
    }
}
