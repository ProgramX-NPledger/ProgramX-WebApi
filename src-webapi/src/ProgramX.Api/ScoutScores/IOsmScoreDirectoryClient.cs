namespace ProgramX.Api.ScoutScores;

public sealed record OsmScoreTerm(string Id, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record OsmScoreMember(string Id, string Name, string PatrolId, string PatrolName);

public sealed record OsmScoreAttendance(OsmScoreMember Member, string? Mark)
{
    public bool? Present => Mark switch
    {
        "Yes" => true,
        null => false,
        "No" or "Absent" => null,
        _ => throw new InvalidOperationException("Invalid OSM attendance mark.")
    };
}

public interface IOsmScoreDirectoryClient
{
    Task<IReadOnlyList<OsmScoreTerm>> GetTermsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OsmScoreMember>> GetMembersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OsmScoreAttendance>> GetAttendanceAsync(OsmScoreTerm term, DateOnly date, CancellationToken cancellationToken);
}
