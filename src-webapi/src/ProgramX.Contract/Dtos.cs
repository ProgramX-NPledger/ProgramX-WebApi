namespace ProgramX.Contract;

public sealed record SignInRequest(string Username, string Password);

public sealed record SignInResponse(string AccessToken, string Username, string Email, string Role);

public sealed record AccountDto(Guid Id, string Username, string Email, string Role, string Status);

public sealed record ProvisionAccountRequest(string Username, string Email, string Password);

public sealed record ProvisionAccountResponse(AccountDto Account);

public sealed record UpdateAccountStatusRequest(string Status);

public sealed record UpdateAccountRoleRequest(string Role);

public sealed record ServiceDto(Guid Id, string Name, string FriendlyName, string IconUrl, string PrimaryThemeColor, int DisplayOrder, string Audience, string Status);

public sealed record UpdateServiceRequest(string Name, int DisplayOrder, string Audience);

public sealed record HomeResponse(string Username, string Email, string Role, IReadOnlyCollection<ServiceDto> Services);

public sealed record HealthResponse(string Status, IReadOnlyDictionary<string, string> Services);

public sealed record ErrorEnvelope(ErrorDetails Error);

public sealed record ErrorDetails(string Code, string Message, object? Details);

public sealed record ScoutsAttachmentDto(string Id, string Name, string ContentType, long SizeBytes);

public sealed record ScoutsActivityDto(
    string Id,
    string Type,
    string Title,
    string? Description,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    string? BackgroundColor,
    bool? LocationAvailable,
    string? KitListName,
    DateOnly? ConfirmationDeadline,
    bool? NeedsHelpers,
    bool? AtHomeEnabled,
    IReadOnlyList<ScoutsAttachmentDto> Attachments,
    string ParentPortalUrl);

public sealed record ScoutsActivityPageDto(IReadOnlyList<ScoutsActivityDto> Items, int Offset, int Limit, bool HasMore);

public sealed record ScoutsFeedItemDto(string Title, string Url, DateTimeOffset? PublishedAt, string? Summary, string Source, string PillColour);

public sealed record ScoutsFeedsResponse(IReadOnlyList<ScoutsFeedItemDto> Items, IReadOnlyList<string> UnavailableSources);

public sealed record OsmStatusResponse(bool ClientConfigured, bool ClientSecretStored, bool Authorised, DateTimeOffset? AccessTokenExpiresAt);

public sealed record OsmClientSecretRequest(string ClientSecret);

public sealed record OsmAuthorizationStartResponse(string AuthorizationUrl);

public sealed record OsmAuthorizationCompleteRequest(string Code, string State);
