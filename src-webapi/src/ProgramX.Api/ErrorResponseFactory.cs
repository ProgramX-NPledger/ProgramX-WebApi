using Microsoft.AspNetCore.Mvc;
using ProgramX.Contract;

namespace ProgramX.Api;

public static class ErrorResponseFactory
{
    public static ObjectResult Create(int status, string code, string message, object? details = null)
    {
        return new ObjectResult(new ErrorEnvelope(new ErrorDetails(code, message, details)))
        {
            StatusCode = status
        };
    }
}
