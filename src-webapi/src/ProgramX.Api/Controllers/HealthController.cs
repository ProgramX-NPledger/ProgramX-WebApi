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
        var connected = await _db.Database.CanConnectAsync(cancellationToken);
        var status = connected ? "healthy" : "unhealthy";
        var result = new HealthResponse(status, new Dictionary<string, string>
        {
            ["database"] = status
        });
        return connected ? Ok(result) : StatusCode(503, result);
    }
}
