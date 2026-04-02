using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Workspaces.Domain;

namespace Scrumbly.Modules.Workspaces.Application;

public interface IWorkspacesDbContext
{
    DbSet<Workspace> Workspaces { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

