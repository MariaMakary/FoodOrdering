namespace Client.Web.Services;

public static class CategoryIcons
{
    public const string Letter = "letter";

    private static readonly (string Icon, string[] Words)[] Rules =
    [
        ("burger", ["burger"]),
        ("wrap", ["wrap", "sandwich"]),
        ("salad", ["salad"]),
        ("side", ["side", "fries"]),
        ("drink", ["drink", "juice", "beverage"]),
        ("plate", ["plate", "main", "grill"])
    ];

    public static string Of(string categoryName)
    {
        foreach ((string icon, string[] words) in Rules)
        {
            if (words.Any(w => categoryName.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                return icon;
            }
        }

        return Letter;
    }
}
