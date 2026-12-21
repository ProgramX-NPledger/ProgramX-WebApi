using System.Text;
using ProgramX.Contract;

namespace ProgramX.Api.Scouts;

public sealed class FixtureScoutsOsmClient : IScoutsOsmClient
{
    private readonly IReadOnlyCollection<ScoutsActivityDto> _activities =
    [
        new(
            "demo-first-aid",
            "meeting",
            "Cubs First Aid",
            new DateTimeOffset(2026, 12, 22, 18, 30, 0, TimeSpan.Zero),
            "Meeting",
            "Location is available; details remain in Parent Portal",
            "Approved Cub meeting covering practical first aid activities.",
            [
                new ScoutsAttachmentDto("kit-list", "Winter Camp Kit List", "PDF", 248 * 1024),
                new ScoutsAttachmentDto("consent-reminder", "Consent Reminder", "PDF", 96 * 1024)
            ]),
        new(
            "winter-camp",
            "event",
            "District Winter Camp",
            new DateTimeOffset(2027, 1, 9, 9, 0, 0, TimeSpan.Zero),
            "Event",
            "Location is available; details remain in Parent Portal",
            "Approved district event and winter activity programme.",
            [new ScoutsAttachmentDto("kit-list", "Winter Camp Kit List", "PDF", 248 * 1024)])
    ];

    public Task<IReadOnlyCollection<ScoutsActivityDto>> GetActivitiesAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var result = _activities
            .Where(x => !from.HasValue || x.Start >= from.Value)
            .Where(x => !to.HasValue || x.Start <= to.Value)
            .OrderBy(x => x.Start)
            .ToArray();
        return Task.FromResult<IReadOnlyCollection<ScoutsActivityDto>>(result);
    }

    public Task<ScoutsActivityDto?> GetActivityAsync(
        string type,
        string id,
        CancellationToken cancellationToken)
    {
        var result = _activities.FirstOrDefault(x =>
            x.Type.Equals(type, StringComparison.OrdinalIgnoreCase) &&
            x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(result);
    }

    public Task<ScoutsAttachmentResult?> GetAttachmentAsync(
        string type,
        string id,
        string attachmentId,
        CancellationToken cancellationToken)
    {
        var activity = _activities.FirstOrDefault(x =>
            x.Type.Equals(type, StringComparison.OrdinalIgnoreCase) &&
            x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        var attachment = activity?.Attachments.FirstOrDefault(x =>
            x.Id.Equals(attachmentId, StringComparison.OrdinalIgnoreCase));
        if (attachment is null)
        {
            return Task.FromResult<ScoutsAttachmentResult?>(null);
        }

        const string text = "ProgramX Scouts fixture attachment. OSM production content is provided by the approved API.";
        var content = Encoding.UTF8.GetBytes(text);
        return Task.FromResult<ScoutsAttachmentResult?>(
            new ScoutsAttachmentResult(content, "application/pdf", $"{attachment.Name}.pdf"));
    }
}
