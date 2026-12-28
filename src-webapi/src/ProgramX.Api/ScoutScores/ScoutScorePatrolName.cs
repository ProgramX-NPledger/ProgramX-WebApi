namespace ProgramX.Api.ScoutScores;

internal static class ScoutScorePatrolName
{
    public static string Normalize(string name)
    {
        var trimmed = name.TrimEnd();
        if (trimmed.EndsWith("APL", StringComparison.Ordinal))
            return trimmed[..^3].TrimEnd();
        if (trimmed.EndsWith("PL", StringComparison.Ordinal))
            return trimmed[..^2].TrimEnd();
        return name;
    }
}
