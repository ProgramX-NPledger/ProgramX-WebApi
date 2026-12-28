namespace ProgramX.Api.ScoutScores;

public sealed record OsmScoreTerm(string Id, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record OsmScoreMember(string Id, string Name, string PatrolId, string PatrolName);

public interface IOsmScoreDirectoryClient
{
    Task<IReadOnlyList<OsmScoreTerm>> GetTermsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OsmScoreMember>> GetMembersAsync(CancellationToken cancellationToken);
}
