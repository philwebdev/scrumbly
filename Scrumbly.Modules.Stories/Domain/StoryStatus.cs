namespace Scrumbly.Modules.Stories.Domain;

public enum StoryStatus
{
    Backlog = 1,
    /// <summary>
    /// Refined and ready to be picked up.
    /// </summary>
    Ready = 2,

    /// <summary>
    /// Legacy value kept for backward-compatibility with existing DB rows.
    /// Prefer InProgress for new stories.
    /// </summary>
    InSprint = 3,

    InProgress = 4,
    InReview = 5,
    Blocked = 6,
    Done = 7,
    Canceled = 8,
    Archived = 9,
}

