using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Teams.Domain;

namespace Scrumbly.Modules.Teams.Application;

public interface ITeamsDbContext
{
    DbSet<Team> Teams { get; }
    DbSet<TeamMember> TeamMembers { get; }
    DbSet<TeamSettings> TeamSettings { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

