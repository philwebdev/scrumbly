namespace Scrumbly.Modules.PlanningPoker.Domain;

public sealed class PokerVote
{
    public Guid SessionId { get; set; }
    public string UserId { get; set; } = "";

    public string Value { get; set; } = "";
    public DateTimeOffset VotedAt { get; set; } = DateTimeOffset.UtcNow;
}

