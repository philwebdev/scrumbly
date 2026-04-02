namespace Scrumbly.Modules.PlanningPoker.Domain;

public sealed class PokerSession
{
    public Guid Id { get; set; }
    public Guid StoryId { get; set; }

    public PokerSessionState State { get; set; } = PokerSessionState.Open;

    public string CreatedByUserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

