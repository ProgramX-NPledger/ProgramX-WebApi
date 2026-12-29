namespace ProgramX.Contract;

/// <summary>Credentials for the first administrator account.</summary>
public sealed record BootstrapAdminRequest(string? Email, string? Password);

public sealed record SignInRequest(string Username, string Password);

public sealed record SignInResponse(string AccessToken, string Username, string Email, string Role, bool HasScoutsRole, IReadOnlyCollection<string>? Roles = null);

public sealed record AccountDto(Guid Id, string Username, string Email, string Role, string Status, bool HasScoutsRole, bool HasScoutingRole);

public sealed record ProvisionAccountRequest(string Username, string Email, string Password);

public sealed record ProvisionAccountResponse(AccountDto Account);

public sealed record UpdateAccountStatusRequest(string Status);

public sealed record UpdateAccountRoleRequest(string Role);

public sealed record UpdateScoutsRoleRequest(bool? Enabled);

public sealed record UpdateScoutingRoleRequest(bool? Enabled);

public sealed record ServiceDto(Guid Id, string Name, string FriendlyName, string IconUrl, string PrimaryThemeColor, int DisplayOrder, string Audience, string Status);

public sealed record UpdateServiceRequest(string Name, int DisplayOrder, string Audience);

public sealed record HomeResponse(string Username, string Email, string Role, IReadOnlyCollection<ServiceDto> Services, bool HasScoutsRole, IReadOnlyCollection<string>? Roles = null);

public sealed record HealthResponse(string Status, IReadOnlyDictionary<string, string> Services);

public sealed record ErrorEnvelope(ErrorDetails Error);

public sealed record ErrorDetails(string Code, string Message, object? Details);

public sealed record ScoutsAttachmentDto(string Id, string Name, string Type, long SizeBytes);

public sealed record ScoutsActivityDto(
    string Id,
    string Type,
    string Title,
    DateTimeOffset Start,
    string Status,
    string Location,
    string? Description,
    IReadOnlyCollection<ScoutsAttachmentDto> Attachments);

public sealed record ScoutsActivitiesResponse(
    IReadOnlyCollection<ScoutsActivityDto> Items,
    int Offset,
    int Limit,
    bool HasMore);

/// <summary>A post or event from one of the Scouts sources.</summary>
public sealed record ScoutsRssPostDto(string Source, string Title, DateTimeOffset Published, string Url, string DateKind);

/// <summary>Recent items and the sources that could not be loaded.</summary>
public sealed record ScoutsRssResponse(IReadOnlyList<ScoutsRssPostDto> Items, IReadOnlyList<string> UnavailableSources);
