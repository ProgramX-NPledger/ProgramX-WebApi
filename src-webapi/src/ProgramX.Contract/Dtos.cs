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
