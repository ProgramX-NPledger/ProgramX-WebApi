using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

[ApiController]
[Route("api/scouts/share")]
public sealed class ScoutsShareController(IOsmUpcomingClient upcoming, IConfiguration configuration) : ControllerBase
{
    [HttpGet("{type}/{id}")]
    [EnableRateLimiting("scouts-share")]
    [Produces("text/html")]
    public async Task<IActionResult> Get(string type, string id, [FromQuery] string origin, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if ((type != "meeting" && type != "event") || string.IsNullOrEmpty(id) ||
            id.Length > 20 || !id.All(char.IsAsciiDigit))
            return BadRequest();

        var allowedOrigins = configuration["Frontend:Origins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? ["http://localhost:4200"];
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var frontend) ||
            (frontend.Scheme != Uri.UriSchemeHttps && frontend.Scheme != Uri.UriSchemeHttp) ||
            frontend.AbsoluteUri.TrimEnd('/') != frontend.GetLeftPart(UriPartial.Authority) ||
            !allowedOrigins.Contains(frontend.GetLeftPart(UriPartial.Authority), StringComparer.OrdinalIgnoreCase))
            return BadRequest();

        try
        {
            var activity = (await upcoming.GetUpcomingAsync(cancellationToken))
                .FirstOrDefault(item => item.Type == type && item.Id == id);
            if (activity is null)
                return NotFound();

            var frontendOrigin = frontend.GetLeftPart(UriPartial.Authority);
            var whatsapp = Request.Query["service"] == "1stmarown-scouts" &&
                Request.Query["src"] == "whatsapp" && Request.Query["typ"] == "vanilla";
            var tracking = whatsapp ? "&src=whatsapp&typ=vanilla" : "";
            var detailUrl = $"{frontendOrigin}/scouts/upcoming/{type}/{id}?service=1stmarown-scouts{tracking}";
            var previewUrl = QueryHelpers.AddQueryString(
                $"{frontend.Scheme}://{Request.Host}{Request.PathBase}{Request.Path}" +
                (whatsapp ? "?service=1stmarown-scouts&src=whatsapp&typ=vanilla" : ""), "origin", frontendOrigin);
            var date = activity.Date.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"));
            var time = activity.StartTime is null ? "Time to be confirmed" :
                activity.EndTime is null ? activity.StartTime : $"{activity.StartTime} – {activity.EndTime}";
            var description = $"{date}, {time} | 1st Marown Scouts";
            Func<string, string> encode = HtmlEncoder.Default.Encode;
            Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'";
            return Content($"""
                <!doctype html>
                <html lang="en"><head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{encode(activity.Title)}</title>
                <meta property="og:type" content="website">
                <meta property="og:title" content="{encode(activity.Title)}">
                <meta property="og:description" content="{encode(description)}">
                <meta property="og:url" content="{encode(previewUrl)}">
                <meta property="og:image" content="{encode(frontendOrigin + "/scouts-logo.png")}">
                <meta property="og:image:alt" content="Scouts logo">
                </head><body>
                <p><a id="activity" href="{encode(detailUrl)}">Open activity details</a></p>
                <script>location.replace(document.getElementById('activity').href);</script>
                </body></html>
                """, "text/html; charset=utf-8");
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            return new ContentResult
            {
                StatusCode = exception.StatusCode,
                ContentType = "text/html; charset=utf-8",
                Content = "Scouts activity details are unavailable. Please try again later."
            };
        }
    }
}
