using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Data;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    private readonly ProgramXDbContext _db;

    public HealthController(ProgramXDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        try
        {
            await _db.Database.CanConnectAsync(cancellationToken);
            var result = new HealthResponse("healthy", new Dictionary<string, string>
            {
                ["database"] = "healthy"
            });
            return Ok(result);
        }
        catch
        {
            var result = new HealthResponse("unhealthy", new Dictionary<string, string>
            {
                ["database"] = "unhealthy"
            });
            return StatusCode(503, result);
        }
    }
}
