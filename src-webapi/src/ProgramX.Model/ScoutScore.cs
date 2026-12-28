namespace ProgramX.Model;

public sealed class ScoutScore
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string MemberId { get; set; }
    public required string PatrolId { get; set; }
    public required string PatrolName { get; set; }
    public DateOnly ScoreDate { get; set; }
    public DateTimeOffset EnteredAt { get; set; }
    public Guid EnteredByUserId { get; set; }
    public required string ReasonId { get; set; }
    public required string ReasonName { get; set; }
    public int ScoreValue { get; set; }
    public string? Details { get; set; }
    public bool Displayed { get; set; } = true;
    public string? TermId { get; set; }
    public string? TermName { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
}
