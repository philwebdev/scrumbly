using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Scrumbly.Modules.Identity;
using Scrumbly.Modules.Teams.Domain;
using Scrumbly.Modules.Workspaces.Domain;

namespace Scrumbly.Infrastructure.Data;

/// <summary>
/// Ensures the configured admin user has <see cref="TeamRole.ScrumMaster"/> on the demo team:
/// creates demo workspace/team if missing, then adds membership or promotes Developer → ScrumMaster.
/// </summary>
public static class DefaultScrumMasterSeeder
{
    private static readonly Guid DemoWorkspaceId = Guid.Parse("a1b2c3d4-e5f6-4789-a012-3456789abcde");
    private static readonly Guid DemoTeamId = Guid.Parse("b2c3d4e5-f6a7-4890-b123-456789abcdef");

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger, CancellationToken ct = default)
    {
        var username = configuration["ADMIN_USERNAME"];
        if (string.IsNullOrWhiteSpace(username))
        {
            username = "admin";
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByNameAsync(username);
        if (user is null)
        {
            logger.LogInformation("Default ScrumMaster seed skipped (user {Username} not found).", username);
            return;
        }

        if (await db.TeamMembers.AnyAsync(m => m.UserId == user.Id && m.Role == TeamRole.ScrumMaster, ct))
        {
            logger.LogInformation("Default ScrumMaster seed skipped (user already has a ScrumMaster membership).");
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await EnsureDemoWorkspaceAsync(db, user.Id, ct);
            await EnsureDemoTeamAndSettingsAsync(db, ct);
            await EnsureScrumMasterOnDemoTeamAsync(db, user.Id, logger, ct);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            logger.LogInformation("Demo workspace/team OK; user {Username} is ScrumMaster on team {TeamId}.", username, DemoTeamId);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static async Task EnsureDemoWorkspaceAsync(AppDbContext db, string ownerUserId, CancellationToken ct)
    {
        if (await db.Workspaces.AnyAsync(w => w.Id == DemoWorkspaceId, ct))
        {
            return;
        }

        db.Workspaces.Add(new Workspace
        {
            Id = DemoWorkspaceId,
            Name = "Demo workspace",
            CreatedByUserId = ownerUserId,
        });
    }

    private static async Task EnsureDemoTeamAndSettingsAsync(AppDbContext db, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(t => t.Id == DemoTeamId, ct))
        {
            db.Teams.Add(new Team
            {
                Id = DemoTeamId,
                WorkspaceId = DemoWorkspaceId,
                Name = "Demo team",
            });
            db.TeamSettings.Add(new TeamSettings
            {
                TeamId = DemoTeamId,
                DeckType = PlanningDeckType.Fibonacci,
                DeckValuesJson = JsonSerializer.Serialize(DefaultDecks.Fibonacci),
            });
            return;
        }

        if (!await db.TeamSettings.AnyAsync(s => s.TeamId == DemoTeamId, ct))
        {
            db.TeamSettings.Add(new TeamSettings
            {
                TeamId = DemoTeamId,
                DeckType = PlanningDeckType.Fibonacci,
                DeckValuesJson = JsonSerializer.Serialize(DefaultDecks.Fibonacci),
            });
        }
    }

    private static async Task EnsureScrumMasterOnDemoTeamAsync(AppDbContext db, string userId, ILogger logger, CancellationToken ct)
    {
        var membership = await db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == DemoTeamId && m.UserId == userId, ct);
        if (membership is null)
        {
            db.TeamMembers.Add(new TeamMember
            {
                TeamId = DemoTeamId,
                UserId = userId,
                Role = TeamRole.ScrumMaster,
            });
            logger.LogInformation("Added ScrumMaster membership for user on demo team.");
            return;
        }

        if (membership.Role == TeamRole.ScrumMaster)
        {
            return;
        }

        var previous = membership.Role;
        membership.Role = TeamRole.ScrumMaster;
        logger.LogInformation("Updated team membership from {OldRole} to ScrumMaster for demo team.", previous);
    }
}
