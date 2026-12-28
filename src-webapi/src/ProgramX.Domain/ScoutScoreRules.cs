namespace ProgramX.Domain;

public sealed record ScoutScoreReason(string Id, string Name, int Score);

public static class ScoutScoreRules
{
    public static IReadOnlyList<ScoutScoreReason> Reasons { get; } =
    [
        new("attended-session", "Attended session", 1),
        new("did-not-attend", "Did not attend (and no absence explained)", -1),
        new("inspection-infraction", "Inspection infraction", -1),
        new("won-game", "Won game", 1),
        new("duty-patrol-leader", "Duty Patrol Leader", 1),
        new("respect-positive", "Scouting Value: Respect", 1),
        new("respect-negative", "Scouting Value: Respect", -1),
        new("co-operation-positive", "Scouting Value: Co-operation", 1),
        new("co-operation-negative", "Scouting Value: Co-operation", -1),
        new("belief-positive", "Scouting Value: Belief", 1),
        new("belief-negative", "Scouting Value: Belief", -1),
        new("care-positive", "Scouting Value: Care", 1),
        new("care-negative", "Scouting Value: Care", -1),
        new("integrity-positive", "Scouting Value: Integrity", 1),
        new("integrity-negative", "Scouting Value: Integrity", -1)
    ];

    public static ScoutScoreReason? FindReason(string? id) =>
        Reasons.SingleOrDefault(reason => string.Equals(reason.Id, id, StringComparison.Ordinal));
}
