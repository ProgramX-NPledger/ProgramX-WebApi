using System.Globalization;
using ProgramX.Contract;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.ScoutMessages;

public interface IScoutMessagesService
{
    Task<IReadOnlyList<ScoutMessageDto>> GetActiveAsync(CancellationToken cancellationToken);
    Task<ScoutMessagePageDto> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ScoutMessageDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ScoutMessageDto> AddAsync(CreateScoutMessageRequest request, Guid userId, CancellationToken cancellationToken);
    Task<bool> SoftDeleteAsync(IReadOnlyList<Guid> ids, Guid userId, CancellationToken cancellationToken);
}

public sealed class ScoutMessageValidationException(string message) : Exception(message);

public sealed class ScoutMessagesService(IScoutMessageRepository messages, TimeProvider clock) : IScoutMessagesService
{
    public async Task<IReadOnlyList<ScoutMessageDto>> GetActiveAsync(CancellationToken cancellationToken) =>
        (await messages.GetActiveAsync(clock.GetUtcNow(), cancellationToken)).Select(ToDto).ToArray();

    public async Task<ScoutMessagePageDto> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > 15 || page > int.MaxValue / pageSize)
            throw new ScoutMessageValidationException("The message page is invalid.");
        var result = await messages.GetPageAsync(page, pageSize, cancellationToken);
        return new ScoutMessagePageDto(result.Items.Select(ToDto).ToArray(), page, pageSize, result.TotalCount);
    }

    public async Task<ScoutMessageDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var message = await messages.GetByIdAsync(id, cancellationToken);
        return message is null ? null : ToDto(message);
    }

    public async Task<ScoutMessageDto> AddAsync(CreateScoutMessageRequest request, Guid userId, CancellationToken cancellationToken)
    {
        var message = new ScoutMessage
        {
            Id = Guid.NewGuid(),
            Heading = Required(request.Heading, 200, "Heading"),
            Body = Required(request.Body, 10000, "Body"),
            Author = Required(request.Author, 128, "Author"),
            PostedAt = clock.GetUtcNow(),
            ExpiresAt = ParseExpiration(request.ExpirationLocal),
            EnteredByUserId = userId
        };
        await messages.AddAsync(message, cancellationToken);
        return ToDto(message);
    }

    public Task<bool> SoftDeleteAsync(IReadOnlyList<Guid> ids, Guid userId, CancellationToken cancellationToken)
    {
        if (ids.Count is < 1 or > 15 || ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Count)
            throw new ScoutMessageValidationException("Select between 1 and 15 different messages.");
        return messages.SoftDeleteAsync(ids, userId, clock.GetUtcNow(), cancellationToken);
    }

    private static string Required(string? value, int maximumLength, string field)
    {
        var result = value?.Trim();
        return !string.IsNullOrEmpty(result) && result.Length <= maximumLength
            ? result
            : throw new ScoutMessageValidationException($"{field} is required and must be at most {maximumLength} characters.");
    }

    private static DateTimeOffset? ParseExpiration(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var local))
            throw new ScoutMessageValidationException("Enter a valid Isle of Man expiration date and time.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "GMT Standard Time" : "Europe/Isle_of_Man");
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
            throw new ScoutMessageValidationException("The expiration time is skipped or repeated during a clock change. Choose another time.");
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }

    private static ScoutMessageDto ToDto(ScoutMessage message) =>
        new(message.Id, message.Heading, message.Body, message.Author, message.PostedAt, message.ExpiresAt);
}
