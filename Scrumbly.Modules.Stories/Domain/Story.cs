namespace Scrumbly.Modules.Stories.Domain;

public sealed class Story
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public StoryStatus Status { get; set; } = StoryStatus.Backlog;

    public string? AssigneeUserId { get; set; }

    /// <summary>
    /// Stores the final estimate as a label (e.g. "8", "M", "?").
    /// </summary>
    public string? EstimateValue { get; set; }
}

