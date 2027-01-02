namespace ProgramX.Model;

public sealed class PageVisit
{
    public long Id { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public string? IpFingerprint { get; set; }
    public string? Username { get; set; }
    public string UserAgent { get; set; } = "";
    public string? ReferrerOrigin { get; set; }
    public string Page { get; set; } = "";
    public bool NavigatedToParentPortal { get; set; }
    public string QueryString { get; set; } = "";
    public string? Source { get; set; }
    public string? SourceType { get; set; }
    public bool IsAnonymised { get; set; }
    public int? StatusCode { get; set; }
    public DateTimeOffset? RequestStartedAt { get; set; }
    public DateTimeOffset? ResponseCompletedAt { get; set; }
    public double? ResponseDurationMs { get; set; }
}
