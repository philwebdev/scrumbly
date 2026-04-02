using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.PlanningPoker.Domain;

namespace Scrumbly.Modules.PlanningPoker.Application;

public interface IPlanningPokerDbContext
{
    DbSet<PokerSession> PokerSessions { get; }
    DbSet<PokerVote> PokerVotes { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

