using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProgramX.Api.Visits;
using ProgramX.Contract;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/page-visits")]
public sealed class PageVisitsController(IPageVisitService visits) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(32768)]
    [EnableRateLimiting("page-visits")]
    public async Task<IActionResult> Create(CreatePageVisitRequest request, CancellationToken cancellationToken)
    {
        if ((!string.IsNullOrEmpty(request.QueryString) && !request.QueryString.StartsWith('?')) ||
            (request.ReferrerOrigin is not null &&
             (!Uri.TryCreate(request.ReferrerOrigin, UriKind.Absolute, out var origin) ||
              (origin.Scheme != Uri.UriSchemeHttps && origin.Scheme != Uri.UriSchemeHttp) ||
              !string.IsNullOrEmpty(origin.UserInfo) ||
              origin.GetLeftPart(UriPartial.Authority) != request.ReferrerOrigin)) ||
            (request.RequestStartedAt is not null && request.ResponseCompletedAt < request.RequestStartedAt))
            return BadRequest();

        await visits.RecordAsync(request, HttpContext, cancellationToken);
        return NoContent();
    }
}
