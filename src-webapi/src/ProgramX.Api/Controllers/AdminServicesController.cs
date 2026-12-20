using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Contract;
using ProgramX.Domain;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/services")]
[Authorize(Roles = ProgramXConstants.AdminRole)]
public sealed class AdminServicesController : ControllerBase
{
    private readonly IServiceCatalogRepository _services;

    public AdminServicesController(IServiceCatalogRepository services)
    {
        _services = services;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var entries = await _services.GetAllAsync(cancellationToken);
        var dtos = entries.Select(x => new ServiceDto(
            x.Id, x.Name, x.FriendlyName, x.IconUrl, x.PrimaryThemeColor,
            x.DisplayOrder, x.Audience, x.Status)).ToArray();
        return Ok(new { services = dtos });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateServiceRequest request, CancellationToken cancellationToken)
    {
        var service = await _services.GetByIdAsync(id, cancellationToken);
        if (service is null)
        {
            return ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The service was not found.");
        }
        if (request is null
            || string.IsNullOrWhiteSpace(request.Name)
            || request.DisplayOrder < 0
            || (request.Audience != "All" && request.Audience != "Normal" && request.Audience != "Administrators"))
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "Service name, display order, and audience are invalid.");
        }

        service.FriendlyName = request.Name;
        service.DisplayOrder = request.DisplayOrder;
        service.Audience = request.Audience;
        await _services.UpdateAsync(service, cancellationToken);

        var dto = new ServiceDto(
            service.Id, service.Name, service.FriendlyName, service.IconUrl,
            service.PrimaryThemeColor, service.DisplayOrder, service.Audience, service.Status);
        return Ok(new { service = dto });
    }
}
