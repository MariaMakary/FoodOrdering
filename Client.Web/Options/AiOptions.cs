namespace Client.Web.Options;

public class AiOptions
{
    public const string SectionName = "Ai";
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(60);

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model) && !string.IsNullOrWhiteSpace(BaseUrl);

    public bool IsValid =>
        Timeout > TimeSpan.Zero
        && Timeout <= MaxTimeout
        && (string.IsNullOrWhiteSpace(BaseUrl) || Uri.TryCreate(BaseUrl, UriKind.Absolute, out _));
}
