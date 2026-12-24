using System.Security.Cryptography;
using System.Text;
using ProgramX.Contract;

namespace ProgramX.Api.Bootstrap;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class BootstrapProtectedAttribute : Attribute;

public sealed class BootstrapAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IConfiguration configuration, ILogger<BootstrapAccessMiddleware> logger)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<BootstrapProtectedAttribute>() is null)
        {
            await next(context);
            return;
        }

        var userAgent = context.Request.Headers.UserAgent.ToString();
        userAgent = new string(userAgent.Take(512).Where(c => !char.IsControl(c)).ToArray());
        logger.LogInformation(
            "Administrator bootstrap attempt at {TimestampUtc}; remote IP {RemoteIp}; method {Method}; user agent {UserAgent}; trace {TraceId}",
            DateTimeOffset.UtcNow, context.Connection.RemoteIpAddress?.ToString(), context.Request.Method, userAgent, context.TraceIdentifier);

        var configuredSecret = configuration["Bootstrap:Secret"];
        if (string.IsNullOrWhiteSpace(configuredSecret))
        {
            logger.LogWarning("Administrator bootstrap denied: bootstrap secret is not configured. Trace {TraceId}", context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new ErrorEnvelope(
                new ErrorDetails(ProgramXConstants.ErrorCodes.ServiceUnavailable, "Administrator bootstrap is not configured.", null)));
            return;
        }

        var supplied = context.Request.Headers["X-Bootstrap-Secret"];
        if (supplied.Count != 1 || !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(supplied.ToString())),
                SHA256.HashData(Encoding.UTF8.GetBytes(configuredSecret))))
        {
            logger.LogWarning("Administrator bootstrap denied: invalid secret. Trace {TraceId}", context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new ErrorEnvelope(
                new ErrorDetails(ProgramXConstants.ErrorCodes.Unauthorized, "Invalid bootstrap credentials.", null)));
            return;
        }

        await next(context);
    }
}
