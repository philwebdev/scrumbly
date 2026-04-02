namespace Scrumbly.Modules.Stories.Domain;

public sealed class StoryTask
{
    public Guid Id { get; set; }
    public Guid StoryId { get; set; }

    public string Title { get; set; } = "";
    public bool IsDone { get; set; }

    public string? AssigneeUserId { get; set; }

    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

