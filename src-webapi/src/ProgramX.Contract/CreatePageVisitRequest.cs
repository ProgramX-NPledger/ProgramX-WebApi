using System.ComponentModel.DataAnnotations;

namespace ProgramX.Contract;

/// <summary>Information reported by a browser after navigating to a page.</summary>
public sealed record CreatePageVisitRequest
{
    /// <summary>The requested application path, without query or fragment.</summary>
    [Required, MaxLength(8192), RegularExpression(@"^/(?!/)[^?#]*$")]
    public required string Page { get; init; }

    /// <summary>The original query string, including repeated parameters.</summary>
    [MaxLength(16384)]
    public string QueryString { get; init; } = "";

    /// <summary>The referrer's origin, without its path or query.</summary>
    [MaxLength(2048)]
    public string? ReferrerOrigin { get; init; }

    /// <summary>True when the visitor followed a link from this page into Parent Portal.</summary>
    public bool NavigatedToParentPortal { get; init; }

    /// <summary>HTTP status for the initial document request, when available.</summary>
    [Range(100, 599)]
    public int? StatusCode { get; init; }

    /// <summary>Start time of the initial document request, when available.</summary>
    public DateTimeOffset? RequestStartedAt { get; init; }

    /// <summary>Completion time of the initial document response, when available.</summary>
    public DateTimeOffset? ResponseCompletedAt { get; init; }

    /// <summary>Duration of the initial document request and response, when available.</summary>
    [Range(typeof(double), "0", "86400000")]
    public double? ResponseDurationMs { get; init; }
}
