namespace ProgramX.Contract;

public static class ProgramXConstants
{
    public const string AdminRole = "admin";
    public const string NormalRole = "normal";
    public const string ActiveStatus = "Active";
    public const string SuspendedStatus = "Suspended";
    public const string AvailableStatus = "Available";
    public const string RestrictedStatus = "Restricted";
    public const string ScoutsServiceId = "1stmarown-scouts";
    public const string CorrelationIdHeader = "X-Correlation-Id";

    public static class ErrorCodes
    {
        public const string ValidationError = "VALIDATION_ERROR";
        public const string BadRequest = "BAD_REQUEST";
        public const string NotFound = "NOT_FOUND";
        public const string Conflict = "CONFLICT";
        public const string Unauthorized = "UNAUTHORIZED";
        public const string Forbidden = "FORBIDDEN";
        public const string InternalError = "INTERNAL_ERROR";
        public const string RateLimited = "RATE_LIMITED";
        public const string BadGateway = "BAD_GATEWAY";
        public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
        public const string GatewayTimeout = "GATEWAY_TIMEOUT";
    }
}
