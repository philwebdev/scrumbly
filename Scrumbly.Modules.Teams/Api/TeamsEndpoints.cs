using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Identity;
using Scrumbly.Modules.Teams.Application;
using Scrumbly.Modules.Teams.Domain;
using Scrumbly.Modules.Workspaces.Application;
using Scrumbly.Modules.Workspaces.Domain;

namespace Scrumbly.Modules.Teams.Api;

public static class TeamsEndpoints
{
    public static IEndpointRouteBuilder MapTeamsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api")
            .WithTags("Teams")
            .RequireAuthorization();

        group.MapGet("/my/workspaces", ListMyWorkspacesAsync);
        group.MapPost("/workspaces/{workspaceId:guid}/teams", CreateTeamAsync);
        group.MapGet("/workspaces/{workspaceId:guid}/teams", ListTeamsAsync);
        group.MapPatch("/teams/{teamId:guid}", UpdateTeamAsync);

        group.MapGet("/teams/{teamId:guid}/settings", GetSettingsAsync);
        group.MapPut("/teams/{teamId:guid}/settings/deck", UpdateDeckAsync);
        group.MapPut("/teams/{teamId:guid}/configuration", UpdateTeamConfigurationAsync);

        group.MapGet("/teams/{teamId:guid}/members", ListMembersAsync);
        group.MapPost("/teams/{teamId:guid}/members", AddMemberAsync);
        group.MapPost("/teams/{teamId:guid}/members/invite", InviteMemberAsync);
        group.MapPut("/teams/{teamId:guid}/members/{userId}/role", UpdateMemberRoleAsync);
        group.MapDelete("/teams/{teamId:guid}/members/{userId}", RemoveMemberAsync);

        group.MapGet("/teams/{teamId:guid}/me", GetMyMembershipAsync);

        return app;
    }

    private static async Task<IResult> UpdateTeamAsync(
        Guid teamId,
        UpdateTeamRequest request,
        ClaimsPrincipal principal,
        IWorkspacesDbContext workspacesDb,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var team = await teamsDb.Teams.FirstOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null) return Results.NotFound();

        // Allow: workspace owner OR team ScrumMaster
        var isOwner = await workspacesDb.Workspaces.AnyAsync(w => w.Id == team.WorkspaceId && w.CreatedByUserId == userId, ct);
        if (!isOwner)
        {
            var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
            if (membership is null || membership.Role != TeamRole.ScrumMaster) return Results.Forbid();
        }

        if (request.Name is null)
        {
            return Results.BadRequest(new { message = "Missing name." });
        }
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
        {
            return Results.BadRequest(new { message = "Name must be at least 2 characters." });
        }

        team.Name = request.Name.Trim();
        await teamsDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ListMyWorkspacesAsync(
        ClaimsPrincipal principal,
        IWorkspacesDbContext workspacesDb,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var memberWorkspaceIds = await teamsDb.TeamMembers
            .Join(teamsDb.Teams, m => m.TeamId, t => t.Id, (m, t) => new { m.UserId, t.WorkspaceId })
            .Where(x => x.UserId == userId)
            .Select(x => x.WorkspaceId)
            .Distinct()
            .ToListAsync(ct);

        var items = await workspacesDb.Workspaces
            .Where(w => w.CreatedByUserId == userId || memberWorkspaceIds.Contains(w.Id))
            .OrderBy(w => w.Name)
            .Select(w => new WorkspaceListItemDto(w.Id, w.Name))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> CreateTeamAsync(
        Guid workspaceId,
        CreateTeamRequest request,
        ClaimsPrincipal principal,
        IWorkspacesDbContext workspacesDb,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var workspaceExists = await workspacesDb.Workspaces.AnyAsync(w =>
            w.Id == workspaceId && w.CreatedByUserId == userId, ct);
        if (!workspaceExists)
        {
            return Results.NotFound();
        }

        var team = new Team
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Name = request.Name.Trim(),
        };

        teamsDb.Teams.Add(team);
        teamsDb.TeamMembers.Add(new TeamMember
        {
            TeamId = team.Id,
            UserId = userId,
            Role = TeamRole.ScrumMaster,
        });
        teamsDb.TeamSettings.Add(new TeamSettings
        {
            TeamId = team.Id,
            DeckType = PlanningDeckType.Fibonacci,
            DeckValuesJson = System.Text.Json.JsonSerializer.Serialize(DefaultDecks.Fibonacci),
        });

        await teamsDb.SaveChangesAsync(ct);
        return Results.Created($"/api/teams/{team.Id}", new TeamDto(team.Id, team.WorkspaceId, team.Name));
    }

    private static async Task<IResult> ListTeamsAsync(
        Guid workspaceId,
        ClaimsPrincipal principal,
        IWorkspacesDbContext workspacesDb,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var canAccessWorkspace = await workspacesDb.Workspaces.AnyAsync(w =>
            w.Id == workspaceId && w.CreatedByUserId == userId, ct);
        if (!canAccessWorkspace)
        {
            canAccessWorkspace = await teamsDb.TeamMembers
                .Join(teamsDb.Teams, m => m.TeamId, t => t.Id, (m, t) => new { m.UserId, t.WorkspaceId })
                .AnyAsync(x => x.WorkspaceId == workspaceId && x.UserId == userId, ct);
        }
        if (!canAccessWorkspace)
        {
            return Results.Forbid();
        }

        var items = await teamsDb.Teams
            .Where(t => t.WorkspaceId == workspaceId)
            .OrderBy(t => t.Name)
            .Select(t => new TeamDto(t.Id, t.WorkspaceId, t.Name))
            .ToListAsync(ct);

        // Developer rule: if you are not workspace owner, you should only see teams where you are a member.
        if (!await workspacesDb.Workspaces.AnyAsync(w => w.Id == workspaceId && w.CreatedByUserId == userId, ct))
        {
            var myTeamIds = await teamsDb.TeamMembers
                .Where(m => m.UserId == userId)
                .Select(m => m.TeamId)
                .ToListAsync(ct);

            items = items.Where(t => myTeamIds.Contains(t.Id)).ToList();
        }

        return Results.Ok(items);
    }

    private static async Task<IResult> GetSettingsAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (!isMember)
        {
            return Results.Forbid();
        }

        var settings = await teamsDb.TeamSettings.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
        if (settings is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(new TeamSettingsDto(
            teamId,
            settings.DeckType.ToString(),
            settings.DeckValuesJson,
            settings.SelfAssignStories,
            settings.DevCanEditTitle,
            settings.DevCanEditDescription,
            settings.DevCanEditStatus));
    }

    private static async Task<IResult> UpdateTeamConfigurationAsync(
        Guid teamId,
        UpdateTeamConfigurationRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        var settings = await teamsDb.TeamSettings.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
        if (settings is null)
        {
            settings = new TeamSettings { TeamId = teamId };
            teamsDb.TeamSettings.Add(settings);
        }

        settings.SelfAssignStories = request.SelfAssignStories;
        settings.DevCanEditTitle = request.DevCanEditTitle;
        settings.DevCanEditDescription = request.DevCanEditDescription;
        settings.DevCanEditStatus = request.DevCanEditStatus;

        await teamsDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> UpdateDeckAsync(
        Guid teamId,
        UpdateDeckRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        if (membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        var settings = await teamsDb.TeamSettings.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
        if (settings is null)
        {
            settings = new TeamSettings { TeamId = teamId };
            teamsDb.TeamSettings.Add(settings);
        }

        if (!Enum.TryParse<PlanningDeckType>(request.DeckType, ignoreCase: true, out var deckType))
        {
            return Results.BadRequest(new { message = "Invalid deckType." });
        }

        settings.DeckType = deckType;
        settings.DeckValuesJson = request.DeckValuesJson ?? settings.DeckValuesJson;

        await teamsDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ListMembersAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        UserManager<ApplicationUser> users,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (!isMember)
        {
            return Results.Forbid();
        }

        var members = await teamsDb.TeamMembers
            .Where(m => m.TeamId == teamId)
            .OrderByDescending(m => m.Role == TeamRole.ScrumMaster)
            .ThenBy(m => m.UserId)
            .ToListAsync(ct);

        var memberIds = members.Select(m => m.UserId).Distinct().ToList();
        var userLookup = await users.Users
            .Where(u => memberIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName })
            .ToDictionaryAsync(x => x.Id, x => x.UserName, ct);

        var items = members.Select(m =>
            new TeamMemberDto(
                m.UserId,
                userLookup.TryGetValue(m.UserId, out var name) ? name : null,
                m.Role.ToString()
            ));

        return Results.Ok(items);
    }

    private static async Task<IResult> AddMemberAsync(
        Guid teamId,
        AddMemberRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        UserManager<ApplicationUser> users,
        CancellationToken ct)
    {
        var currentUserId = principal.GetRequiredUserId();
        var currentMembership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == currentUserId, ct);
        if (currentMembership is null || currentMembership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return Results.BadRequest(new { message = "username is required." });
        }

        var username = request.Username.Trim();
        var user = await users.FindByNameAsync(username);
        if (user is null)
        {
            return Results.NotFound(new { message = "User not found." });
        }

        if (!Enum.TryParse<TeamRole>(request.Role, ignoreCase: true, out var role))
        {
            return Results.BadRequest(new { message = "Invalid role." });
        }

        var exists = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == user.Id, ct);
        if (exists)
        {
            return Results.Conflict(new { message = "User is already a member." });
        }

        var member = new TeamMember { TeamId = teamId, UserId = user.Id, Role = role };
        teamsDb.TeamMembers.Add(member);
        await teamsDb.SaveChangesAsync(ct);

        return Results.Created($"/api/teams/{teamId}/members/{user.Id}", new TeamMemberDto(user.Id, user.UserName, role.ToString()));
    }

    private static async Task<IResult> UpdateMemberRoleAsync(
        Guid teamId,
        string userId,
        UpdateMemberRoleRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var currentUserId = principal.GetRequiredUserId();
        var currentMembership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == currentUserId, ct);
        if (currentMembership is null || currentMembership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        if (!Enum.TryParse<TeamRole>(request.Role, ignoreCase: true, out var role))
        {
            return Results.BadRequest(new { message = "Invalid role." });
        }

        var member = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (member is null)
        {
            return Results.NotFound();
        }

        member.Role = role;
        await teamsDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> RemoveMemberAsync(
        Guid teamId,
        string userId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var currentUserId = principal.GetRequiredUserId();
        var currentMembership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == currentUserId, ct);
        if (currentMembership is null || currentMembership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        var member = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (member is null)
        {
            return Results.NotFound();
        }

        var scrumMasterCount = await teamsDb.TeamMembers.CountAsync(m => m.TeamId == teamId && m.Role == TeamRole.ScrumMaster, ct);
        if (member.Role == TeamRole.ScrumMaster && scrumMasterCount <= 1)
        {
            return Results.BadRequest(new { message = "A team must have at least one ScrumMaster." });
        }

        teamsDb.TeamMembers.Remove(member);
        await teamsDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> GetMyMembershipAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        return Results.Ok(new MyTeamMembershipDto(teamId, membership.Role.ToString()));
    }

    private static async Task<IResult> InviteMemberAsync(
        Guid teamId,
        InviteMemberRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        UserManager<ApplicationUser> users,
        CancellationToken ct)
    {
        var currentUserId = principal.GetRequiredUserId();
        var currentMembership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == currentUserId, ct);
        if (currentMembership is null || currentMembership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return Results.BadRequest(new { message = "username is required." });
        }

        if (!Enum.TryParse<TeamRole>(request.Role, ignoreCase: true, out var role))
        {
            return Results.BadRequest(new { message = "Invalid role." });
        }

        var username = request.Username.Trim();

        var user = await users.FindByNameAsync(username);
        string? temporaryPassword = null;

        if (user is null)
        {
            temporaryPassword = GenerateTemporaryPassword();
            user = new ApplicationUser { UserName = username, MustChangePassword = true };
            var create = await users.CreateAsync(user, temporaryPassword);
            if (!create.Succeeded)
            {
                return Results.ValidationProblem(create.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            }
        }

        var exists = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == user.Id, ct);
        if (!exists)
        {
            teamsDb.TeamMembers.Add(new TeamMember { TeamId = teamId, UserId = user.Id, Role = role });
            await teamsDb.SaveChangesAsync(ct);
        }

        return Results.Ok(new InviteMemberResponse(user.Id, user.UserName, role.ToString(), temporaryPassword));
    }

    private static string GenerateTemporaryPassword()
    {
        // Must satisfy: length >= 8 and require digit.
        // We generate a 12-char base32-ish string and force at least one digit.
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
        const string digits = "0123456789";
        Span<char> buffer = stackalloc char[12];
        Span<byte> bytes = stackalloc byte[12];
        RandomNumberGenerator.Fill(bytes);
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = letters[bytes[i] % letters.Length];
        }

        buffer[buffer.Length - 1] = digits[bytes[0] % digits.Length];
        return new string(buffer);
    }

    public sealed record CreateTeamRequest(string Name);
    public sealed record UpdateTeamRequest(string? Name);
    public sealed record TeamDto(Guid Id, Guid WorkspaceId, string Name);
    public sealed record WorkspaceListItemDto(Guid Id, string Name);
    public sealed record UpdateDeckRequest(string DeckType, string? DeckValuesJson);
    public sealed record UpdateTeamConfigurationRequest(
        bool SelfAssignStories,
        bool DevCanEditTitle,
        bool DevCanEditDescription,
        bool DevCanEditStatus);
    public sealed record TeamSettingsDto(
        Guid TeamId,
        string DeckType,
        string DeckValuesJson,
        bool SelfAssignStories,
        bool DevCanEditTitle,
        bool DevCanEditDescription,
        bool DevCanEditStatus);
    public sealed record TeamMemberDto(string UserId, string? Username, string Role);
    public sealed record AddMemberRequest(string Username, string Role);
    public sealed record InviteMemberRequest(string Username, string Role);
    public sealed record InviteMemberResponse(string UserId, string? Username, string Role, string? TemporaryPassword);
    public sealed record UpdateMemberRoleRequest(string Role);
    public sealed record MyTeamMembershipDto(Guid TeamId, string Role);
}

internal static class ClaimsPrincipalExtensions
{
    public static string GetRequiredUserId(this ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("Missing user id claim.");
        }

        return userId;
    }
}

