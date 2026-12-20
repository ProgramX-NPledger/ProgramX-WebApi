namespace ProgramX.Platform.Feeds;

public sealed class FeedSource
{
    public string Name { get; set; } = string.Empty;
    public string PageUrl { get; set; } = string.Empty;
    public string Pill { get; set; } = string.Empty;
    public string PillColour { get; set; } = "neutral";
}

public sealed class FeedsOptions
{
    public const string SectionName = "Feeds";

    public int MaxItemsPerSource { get; set; } = 10;
    public int RequestTimeoutSeconds { get; set; } = 10;
    public int MaxResponseBytes { get; set; } = 2 * 1024 * 1024;

    public FeedSource[] Sources { get; set; } =
    [
        new() { Name = "1st Marown Scouts", PageUrl = "https://1stmarown.manxscouts.org.uk/category/scouts/", Pill = "1st Marown Scouts", PillColour = "purple" },
        new() { Name = "Manx Scouts Events", PageUrl = "https://scouts.im/events", Pill = "Manx Scouts Events", PillColour = "green" },
        new() { Name = "UK Scouts", PageUrl = "https://www.scouts.org.uk/news/", Pill = "Scouts UK", PillColour = "blue" }
    ];
}

public sealed record FeedItem(string Title, string Url, DateTimeOffset? PublishedAt, string? Summary, string Source, string PillColour);

public sealed record FeedResult(IReadOnlyList<FeedItem> Items, IReadOnlyList<string> UnavailableSources);

public interface IFeedService
{
    Task<FeedResult> GetLatestAsync(CancellationToken cancellationToken);
}
