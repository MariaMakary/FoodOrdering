namespace Admin.Web.Options;

public class MenuOptions
{
    public const string SectionName = "Menu";

    public string PhotoBaseUrl { get; set; } = string.Empty;
    public long MaxPhotoBytes { get; set; } = 2 * 1024 * 1024;
}
