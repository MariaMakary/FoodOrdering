namespace Client.Web.Options;

public class SeedOptions
{
    public const string SectionName = "Seed";

    public string DemoPassword { get; set; } = string.Empty;

    public string MenuPhotoBaseUrl { get; set; } = string.Empty;

    public string RestaurantTimeZone { get; set; } = "UTC";
}
