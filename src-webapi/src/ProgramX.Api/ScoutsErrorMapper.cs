using Microsoft.AspNetCore.Mvc;
using ProgramX.Contract;
using ProgramX.Domain.Scouts;

namespace ProgramX.Api;

public static class ScoutsErrorMapper
{
    public static ObjectResult Map(HttpContext http, ScoutsContentException exception)
    {
        var details = http.CorrelationDetails();
        switch (exception.Kind)
        {
            case ScoutsFailureKind.RateLimited:
                if (exception.RetryAfter is { } wait)
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                return ErrorResponseFactory.Create(429, ProgramXConstants.ErrorCodes.RateLimited,
                    "Too many requests. Please try again later.", details);
            case ScoutsFailureKind.Timeout:
                return ErrorResponseFactory.Create(504, ProgramXConstants.ErrorCodes.GatewayTimeout,
                    "The Scouts content source did not respond in time.", details);
            case ScoutsFailureKind.InvalidResponse:
                return ErrorResponseFactory.Create(502, ProgramXConstants.ErrorCodes.BadGateway,
                    "The Scouts content source returned an invalid response.", details);
            default:
                return ErrorResponseFactory.Create(503, ProgramXConstants.ErrorCodes.ServiceUnavailable,
                    "The Scouts content is temporarily unavailable.", details);
        }
    }

    public static ObjectResult Validation(HttpContext http, string message) =>
        ErrorResponseFactory.Create(400, ProgramXConstants.ErrorCodes.BadRequest, message, http.CorrelationDetails());
}
