namespace ProgramX.Platform.Osm.Model;

public sealed class OsmOptions
{
    public const string SectionName = "Osm";
    public const string PlaceholderPrefix = "REPLACE_WITH_";

    public string BaseUrl { get; set; } = "https://www.onlinescoutmanager.co.uk";
    public string AuthorizeUrl { get; set; } = "https://www.onlinescoutmanager.co.uk/oauth/authorize";
    public string TokenUrl { get; set; } = "https://www.onlinescoutmanager.co.uk/oauth/token";
    public string ClientId { get; set; } = PlaceholderPrefix + "OSM_CLIENT_ID";
    public string RedirectUri { get; set; } = "http://localhost:4200/osm/callback";
    public string Scopes { get; set; } = "section:programme:read section:event:read";
    public string SectionId { get; set; } = PlaceholderPrefix + "OSM_SECTION_ID";
    public string SectionTimeZone { get; set; } = "Europe/Isle_of_Man";
    public string ParentPortalUrl { get; set; } = "https://www.onlinescoutmanager.co.uk/main.php";
    public int RequestTimeoutSeconds { get; set; } = 10;
    public int MaxConcurrentRequests { get; set; } = 4;
    public int MaxRetries { get; set; } = 2;
    public int RetryBaseDelayMilliseconds { get; set; } = 200;
    public long MaxDownloadBytes { get; set; } = 10 * 1024 * 1024;
    public int AuthorizationStateMinutes { get; set; } = 10;
    public int TokenRefreshSkewSeconds { get; set; } = 60;
    public string[] AllowedAttachmentContentTypes { get; set; } =
    [
        "application/pdf",
        "image/png",
        "image/jpeg",
        "text/plain",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    ];

    public OsmPublicationOptions Publication { get; set; } = new();

    public bool IsConfigured =>
        IsReal(ClientId) && IsReal(SectionId) && IsReal(RedirectUri);

    private static bool IsReal(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !value.StartsWith(PlaceholderPrefix, StringComparison.Ordinal);
}

/// <summary>
/// Explicit publication review control. Nothing is published unless its ID is listed here after a documented
/// review of the title, description, attachment names and attachment contents for personal information.
/// </summary>
public sealed class OsmPublicationOptions
{
    public string[] ApprovedMeetingIds { get; set; } = [];
    public string[] ApprovedEventIds { get; set; } = [];
}
