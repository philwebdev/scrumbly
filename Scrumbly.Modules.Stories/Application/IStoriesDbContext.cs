using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Stories.Domain;

namespace Scrumbly.Modules.Stories.Application;

public interface IStoriesDbContext
{
    DbSet<Story> Stories { get; }
    DbSet<StoryTask> StoryTasks { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

