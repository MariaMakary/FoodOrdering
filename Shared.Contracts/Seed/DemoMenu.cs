namespace Shared.Contracts.Seed;

public static class DemoMenu
{
    public const string PhotoFolder = "/images/demo/";

    public static readonly IReadOnlyList<DemoCategory> Categories =
    [
        Category("starters", "Starters", 1),
        Category("burgers", "Burgers", 2),
        Category("pizza", "Pizza", 3),
        Category("salads", "Salads", 4),
        Category("desserts", "Desserts", 5),
        Category("drinks", "Drinks", 6)
    ];

    public static readonly IReadOnlyList<DemoDish> Dishes =
    [
        Dish("starters", "truffle-fries", "Truffle Parmesan Fries", 5.50m, true,
            "Hand-cut fries tossed in truffle oil, grated parmesan and fresh parsley.",
            ("Cheese sauce", 1.00m), ("Spicy mayo", 0.75m)),
        Dish("starters", "crispy-chicken-tenders", "Crispy Chicken Tenders", 7.90m, false,
            "Buttermilk chicken strips fried golden and crunchy, served with a dip of your choice.",
            ("Honey mustard dip", 0.75m), ("Two extra tenders", 3.00m)),
        Dish("starters", "fresh-spring-rolls", "Fresh Spring Rolls", 6.50m, true,
            "Rice paper rolls with crunchy vegetables, herbs and rice noodles.",
            ("Peanut sauce", 0.75m)),
        Dish("starters", "chicken-skewers", "Shish Tawook Skewers", 8.90m, false,
            "Chargrilled chicken marinated in garlic, lemon and yogurt.",
            ("Garlic toum", 0.75m), ("Extra skewer", 3.50m)),
        Dish("starters", "vegetable-samosas", "Vegetable Samosas", 5.90m, true,
            "Crispy pastry parcels filled with spiced potato and peas.",
            ("Mint yogurt dip", 0.75m)),

        Dish("burgers", "classic-cheeseburger", "Classic Cheeseburger", 9.50m, false,
            "Grilled beef patty, cheddar, lettuce, tomato, pickles and our house sauce.",
            ("Extra cheese", 1.50m), ("Bacon", 2.00m), ("Fries on the side", 2.50m)),
        Dish("burgers", "slider-duo", "Slider Duo", 9.90m, false,
            "Two mini beef burgers with caramelised onions and melted cheese.",
            ("Third slider", 3.50m)),
        Dish("burgers", "smoky-bacon-double", "Smoky Bacon Double", 13.50m, false,
            "Two beef patties, crispy beef bacon, smoked cheddar and barbecue sauce.",
            ("Extra patty", 3.00m), ("Jalapenos", 0.75m)),
        Dish("burgers", "double-cheese-stack", "Double Cheese Stack", 12.50m, false,
            "Two smashed patties with double American cheese and special sauce.",
            ("Extra cheese", 1.50m), ("Fries on the side", 2.50m)),
        Dish("burgers", "wasel-signature-burger", "Wasel Signature Burger", 11.90m, false,
            "Our chef's burger with aged beef, swiss cheese, rocket and truffle mayo.",
            ("Avocado", 1.75m), ("Fried egg", 1.25m)),

        Dish("pizza", "margherita", "Margherita", 10.50m, true,
            "Tomato sauce, fior di latte mozzarella and fresh basil on a wood-fired crust.",
            ("Buffalo mozzarella", 2.50m), ("Fresh basil", 0.50m)),
        Dish("pizza", "pepperoni", "Pepperoni", 12.50m, false,
            "Tomato sauce, mozzarella and a generous layer of beef pepperoni.",
            ("Extra pepperoni", 2.00m), ("Hot honey drizzle", 1.00m)),
        Dish("pizza", "bbq-chicken-pizza", "BBQ Chicken", 13.50m, false,
            "Smoky barbecue sauce, grilled chicken, red onion and mozzarella.",
            ("Extra chicken", 2.50m)),
        Dish("pizza", "four-cheese-pizza", "Four Cheese", 12.90m, true,
            "Mozzarella, gorgonzola, parmesan and goat cheese.",
            ("Truffle oil", 1.50m)),
        Dish("pizza", "spicy-sausage-pizza", "Spicy Sausage", 13.90m, false,
            "Spicy beef sausage, roasted peppers, chili flakes and mozzarella.",
            ("Extra sausage", 2.50m)),
        Dish("pizza", "garden-veggie-pizza", "Garden Veggie", 11.50m, true,
            "Cherry tomatoes, peppers, olives, onions and fresh basil.",
            ("Olives", 0.75m), ("Vegan cheese", 1.50m)),

        Dish("salads", "rainbow-buddha-bowl", "Rainbow Buddha Bowl", 10.90m, true,
            "Avocado, chickpeas, red cabbage, sweet potato and greens with tahini dressing.",
            ("Grilled halloumi", 2.50m), ("Grilled chicken", 3.00m)),
        Dish("salads", "chicken-caesar-salad", "Chicken Caesar Salad", 10.50m, false,
            "Romaine, grilled chicken, croutons, parmesan and creamy caesar dressing.",
            ("Extra parmesan", 1.00m)),
        Dish("salads", "garden-crunch-salad", "Garden Crunch Salad", 8.50m, true,
            "Mixed leaves, radish, cucumber, carrot and seeds with a lemon vinaigrette.",
            ("Feta cheese", 1.50m)),
        Dish("salads", "berry-feta-salad", "Berry and Feta Salad", 9.50m, true,
            "Baby spinach, strawberries, blueberries, feta and balsamic glaze.",
            ("Candied walnuts", 1.25m)),

        Dish("desserts", "chocolate-fudge-cake", "Chocolate Fudge Cake", 6.50m, true,
            "Three layers of rich chocolate sponge with fudge frosting.",
            ("Vanilla ice cream scoop", 1.75m)),
        Dish("desserts", "caramel-sundae", "Salted Caramel Sundae", 5.90m, true,
            "Vanilla ice cream, salted caramel sauce and a crunchy wafer."),
        Dish("desserts", "strawberry-panna-cotta", "Strawberry Panna Cotta", 5.50m, true,
            "Silky vanilla cream topped with fresh strawberries."),
        Dish("desserts", "blueberry-cheesecake", "Blueberry Cheesecake", 6.90m, true,
            "Baked New York cheesecake with a blueberry topping."),
        Dish("desserts", "tiramisu", "Tiramisu", 6.90m, true,
            "Espresso-soaked ladyfingers layered with mascarpone cream and cocoa."),

        Dish("drinks", "mint-lemonade", "Fresh Mint Lemonade", 3.90m, true,
            "Freshly squeezed lemons blended with mint and ice."),
        Dish("drinks", "fresh-orange-juice", "Fresh Orange Juice", 3.90m, true,
            "Squeezed to order from fresh oranges."),
        Dish("drinks", "iced-latte", "Iced Latte", 4.50m, true,
            "Double espresso over ice with cold milk.",
            ("Oat milk", 0.50m), ("Vanilla syrup", 0.50m)),
        Dish("drinks", "iced-lemon-tea", "Iced Lemon Tea", 3.50m, true,
            "Black tea brewed in house with lemon and a touch of honey."),
        Dish("drinks", "chocolate-milkshake", "Chocolate Milkshake", 5.50m, true,
            "Thick chocolate milkshake topped with whipped cream.",
            ("Whipped cream", 0.75m))
    ];

    public static readonly IReadOnlyList<DemoCustomer> Customers =
    [
        Customer(1, "Lara", "Haddad", "+961 71 123 456", "Hamra Street, Building 12, 3rd floor, Beirut"),
        Customer(2, "Karim", "Nassar", "+961 70 234 567", "Armenia Street 45, Mar Mikhael, Beirut"),
        Customer(3, "Maya", "Saleh", "+961 76 345 678", "Sassine Square, Building 8, Achrafieh, Beirut"),
        Customer(4, "Omar", "Fares", "+961 81 456 789", "Rashid Karami Street 21, Verdun, Beirut"),
        Customer(5, "Nour", "Aoun", "+961 03 567 890", "Street 60, Building 3, Badaro, Beirut")
    ];

    public static string CustomerEmail(int number) => $"customer{number}@demo.com";

    private static DemoCategory Category(string key, string name, int sortOrder) =>
        new(DemoSeedIds.Category(key), name, sortOrder);

    private static DemoDish Dish(
        string categoryKey,
        string key,
        string name,
        decimal price,
        bool isVegetarian,
        string description,
        params (string Name, decimal Price)[] extras) =>
        new(
            DemoSeedIds.Dish(key),
            DemoSeedIds.Category(categoryKey),
            name,
            description,
            price,
            $"{PhotoFolder}{key}.jpg",
            isVegetarian,
            extras.Select(e => new DemoExtra(DemoSeedIds.Extra(key, e.Name), e.Name, e.Price)).ToList());

    private static DemoCustomer Customer(int number, string firstName, string lastName, string phone, string address) =>
        new(DemoSeedIds.Customer(number), CustomerEmail(number), firstName, lastName, phone, address);
}
