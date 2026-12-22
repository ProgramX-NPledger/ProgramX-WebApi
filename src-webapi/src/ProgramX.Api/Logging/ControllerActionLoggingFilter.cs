using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ProgramX.Api.Logging;

public sealed class ControllerActionLoggingFilter(
    ILogger<ControllerActionLoggingFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var controllerName = context.RouteData.Values["controller"]?.ToString() ?? "Unknown";
        var actionName = context.RouteData.Values["action"]?.ToString() ?? "Unknown";
        var stopwatch = Stopwatch.StartNew();

        logger.LogInformation(
            "Controller action started: {Controller}.{Action}",
            controllerName,
            actionName);

        var executedContext = await next();
        stopwatch.Stop();

        if (executedContext.Exception is not null)
        {
            logger.LogError(
                executedContext.Exception,
                "Controller action failed: {Controller}.{Action}. DurationMs: {DurationMs}",
                controllerName,
                actionName,
                stopwatch.ElapsedMilliseconds);
            return;
        }

        logger.LogInformation(
            "Controller action completed: {Controller}.{Action}. StatusCode: {StatusCode}. DurationMs: {DurationMs}",
            controllerName,
            actionName,
            context.HttpContext.Response.StatusCode,
            stopwatch.ElapsedMilliseconds);
    }
}
