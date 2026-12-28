namespace ProgramX.Model;

public sealed class ScoutMessage
{
    public Guid Id { get; set; }
    public required string Heading { get; set; }
    public required string Body { get; set; }
    public required string Author { get; set; }
    public DateTimeOffset PostedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public Guid EnteredByUserId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }
}
