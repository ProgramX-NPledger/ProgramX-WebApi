namespace ProgramX.Contract;

/// <summary>A message from the Scouts' leaders and trustees.</summary>
public sealed record ScoutMessageDto(
    Guid Id, string Heading, string Body, string Author, DateTimeOffset PostedAt, DateTimeOffset? ExpiresAt);

/// <summary>A page of non-deleted messages, including expired messages.</summary>
public sealed record ScoutMessagePageDto(IReadOnlyList<ScoutMessageDto> Items, int Page, int PageSize, int TotalCount);

/// <summary>A new message with an optional Isle of Man local expiration time in yyyy-MM-ddTHH:mm format.</summary>
public sealed record CreateScoutMessageRequest(string? Heading, string? Body, string? Author, string? ExpirationLocal);

/// <summary>Identifiers of messages to soft-delete together.</summary>
public sealed record DeleteScoutMessagesRequest(IReadOnlyList<Guid>? Ids);
