using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using Scrumbly.Modules.PlanningPoker.Realtime;
using Scrumbly.Modules.PlanningPoker.Application;
using Scrumbly.Modules.PlanningPoker.Domain;
using Scrumbly.Modules.Stories.Application;
using Scrumbly.Modules.Teams.Application;
using Scrumbly.Modules.Teams.Domain;

namespace Scrumbly.Modules.PlanningPoker.Api;

public static class PlanningPokerEndpoints
{
    public static IEndpointRouteBuilder MapPlanningPokerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api")
            .WithTags("PlanningPoker")
            .RequireAuthorization();

        group.MapPost("/stories/{storyId:guid}/poker-sessions", CreateSessionAsync);
        group.MapPost("/stories/{storyId:guid}/reset-estimate-and-restart", ResetEstimateAndRestartAsync);
        group.MapGet("/stories/{storyId:guid}/active-poker-session", GetActiveSessionAsync);
        group.MapGet("/poker-sessions/{sessionId:guid}", GetSessionAsync);
        group.MapPost("/poker-sessions/{sessionId:guid}/vote", VoteAsync);
        group.MapPost("/poker-sessions/{sessionId:guid}/reveal", RevealAsync);
        group.MapPost("/poker-sessions/{sessionId:guid}/hide", HideAsync);
        group.MapPost("/poker-sessions/{sessionId:guid}/close", CloseAsync);
        group.MapPost("/poker-sessions/{sessionId:guid}/final-estimate", FinalEstimateAsync);

        return app;
    }

    private static async Task<IResult> ResetEstimateAndRestartAsync(
        Guid storyId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        story.EstimateValue = null;

        var session = new PokerSession
        {
            Id = Guid.NewGuid(),
            StoryId = story.Id,
            State = PokerSessionState.Open,
            CreatedByUserId = userId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        pokerDb.PokerSessions.Add(session);
        await storiesDb.SaveChangesAsync(ct);
        await pokerDb.SaveChangesAsync(ct);

        await hub.Clients.Group(PokerHub.TeamGroupName(story.TeamId))
            .SendAsync("activeSessionChanged", new ActiveSessionChangedDto(story.Id, session.Id, session.State.ToString()), ct);

        return Results.Created($"/api/poker-sessions/{session.Id}", new { id = session.Id });
    }

    private static async Task<IResult> GetActiveSessionAsync(
        Guid storyId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        var session = await pokerDb.PokerSessions
            .Where(s => s.StoryId == storyId && s.State != PokerSessionState.Closed)
            .ToListAsync(ct);

        // SQLite provider can't ORDER BY DateTimeOffset reliably; order in-memory.
        var latest = session
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefault();

        if (latest is null)
        {
            return Results.Ok(new ActiveSessionDto(null, null));
        }

        return Results.Ok(new ActiveSessionDto(latest.Id, latest.State.ToString()));
    }

    private static async Task<IResult> CreateSessionAsync(
        Guid storyId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        if (membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        var session = new PokerSession
        {
            Id = Guid.NewGuid(),
            StoryId = story.Id,
            State = PokerSessionState.Open,
            CreatedByUserId = userId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        pokerDb.PokerSessions.Add(session);
        await pokerDb.SaveChangesAsync(ct);

        await hub.Clients.Group(PokerHub.TeamGroupName(story.TeamId))
            .SendAsync("activeSessionChanged", new ActiveSessionChangedDto(story.Id, session.Id, session.State.ToString()), ct);

        return Results.Created($"/api/poker-sessions/{session.Id}", new SessionDto(session.Id, session.StoryId, session.State.ToString(), session.CreatedAt));
    }

    private static async Task<IResult> GetSessionAsync(
        Guid sessionId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        var votes = await pokerDb.PokerVotes
            .Where(v => v.SessionId == sessionId)
            .ToListAsync(ct);

        var masked = session.State == PokerSessionState.Open;

        var voteDtos = votes
            .Select(v => new VoteDto(v.UserId, masked ? null : v.Value, v.VotedAt))
            .ToList();

        var deckValues = await GetDeckValuesAsync(story.TeamId, teamsDb, ct);
        return Results.Ok(new SessionDetailsDto(
            session.Id,
            session.StoryId,
            session.State.ToString(),
            voteDtos,
            deckValues.OrderBy(x => x).ToArray()));
    }

    private static async Task<IResult> VoteAsync(
        Guid sessionId,
        VoteRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        if (session.State != PokerSessionState.Open)
        {
            return Results.BadRequest(new { message = "Session is not open." });
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        var allowedValues = await GetDeckValuesAsync(story.TeamId, teamsDb, ct);
        if (!allowedValues.Contains(request.Value))
        {
            return Results.BadRequest(new { message = "Value not in deck." });
        }

        var existing = await pokerDb.PokerVotes.FirstOrDefaultAsync(v => v.SessionId == sessionId && v.UserId == userId, ct);
        if (existing is null)
        {
            pokerDb.PokerVotes.Add(new PokerVote
            {
                SessionId = sessionId,
                UserId = userId,
                Value = request.Value,
                VotedAt = DateTimeOffset.UtcNow,
            });
        }
        else
        {
            existing.Value = request.Value;
            existing.VotedAt = DateTimeOffset.UtcNow;
        }

        await pokerDb.SaveChangesAsync(ct);

        var details = await BuildSessionDetailsAsync(sessionId, teamsDb, storiesDb, pokerDb, ct);
        await hub.Clients.Group(PokerHub.GroupName(sessionId)).SendAsync("sessionUpdated", details, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> RevealAsync(
        Guid sessionId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        if (session.State != PokerSessionState.Open)
        {
            return Results.BadRequest(new { message = "Session is not open." });
        }

        session.State = PokerSessionState.Revealed;
        await pokerDb.SaveChangesAsync(ct);

        var details = await BuildSessionDetailsAsync(sessionId, teamsDb, storiesDb, pokerDb, ct);
        await hub.Clients.Group(PokerHub.GroupName(sessionId)).SendAsync("sessionUpdated", details, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> HideAsync(
        Guid sessionId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        if (session.State != PokerSessionState.Revealed)
        {
            return Results.BadRequest(new { message = "Session is not revealed." });
        }

        session.State = PokerSessionState.Open;
        await pokerDb.SaveChangesAsync(ct);

        var details = await BuildSessionDetailsAsync(sessionId, teamsDb, storiesDb, pokerDb, ct);
        await hub.Clients.Group(PokerHub.GroupName(sessionId)).SendAsync("sessionUpdated", details, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> CloseAsync(
        Guid sessionId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        // Safety: close ALL non-closed sessions for this story.
        // This prevents "active-poker-session" from returning a lingering Revealed/Open session.
        var openSessions = await pokerDb.PokerSessions
            .Where(s => s.StoryId == story.Id && s.State != PokerSessionState.Closed)
            .ToListAsync(ct);

        foreach (var s in openSessions)
        {
            s.State = PokerSessionState.Closed;
        }
        await pokerDb.SaveChangesAsync(ct);

        foreach (var s in openSessions)
        {
            var details = await BuildSessionDetailsAsync(s.Id, teamsDb, storiesDb, pokerDb, ct);
            await hub.Clients.Group(PokerHub.GroupName(s.Id)).SendAsync("sessionUpdated", details, ct);
        }
        await hub.Clients.Group(PokerHub.TeamGroupName(story.TeamId))
            .SendAsync("activeSessionChanged", new ActiveSessionChangedDto(story.Id, null, PokerSessionState.Closed.ToString()), ct);
        return Results.NoContent();
    }

    private static async Task<IResult> FinalEstimateAsync(
        Guid sessionId,
        FinalEstimateRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        IHubContext<PokerHub> hub,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            return Results.NotFound();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster)
        {
            return Results.Forbid();
        }

        var allowedValues = await GetDeckValuesAsync(story.TeamId, teamsDb, ct);
        if (!allowedValues.Contains(request.Value))
        {
            return Results.BadRequest(new { message = "Value not in deck." });
        }

        story.EstimateValue = request.Value;
        session.State = PokerSessionState.Closed;

        await storiesDb.SaveChangesAsync(ct);
        await pokerDb.SaveChangesAsync(ct);

        var details = await BuildSessionDetailsAsync(sessionId, teamsDb, storiesDb, pokerDb, ct);
        await hub.Clients.Group(PokerHub.GroupName(sessionId)).SendAsync("sessionUpdated", details, ct);
        await hub.Clients.Group(PokerHub.GroupName(sessionId))
            .SendAsync("sessionFinalized", new { estimateValue = request.Value }, ct);
        await hub.Clients.Group(PokerHub.TeamGroupName(story.TeamId))
            .SendAsync("activeSessionChanged", new ActiveSessionChangedDto(story.Id, null, PokerSessionState.Closed.ToString()), ct);

        return Results.NoContent();
    }

    private static async Task<SessionDetailsDto> BuildSessionDetailsAsync(
        Guid sessionId,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        IPlanningPokerDbContext pokerDb,
        CancellationToken ct)
    {
        var session = await pokerDb.PokerSessions.FirstAsync(s => s.Id == sessionId, ct);
        var story = await storiesDb.Stories.FirstAsync(s => s.Id == session.StoryId, ct);

        var deckValues = await GetDeckValuesAsync(story.TeamId, teamsDb, ct);

        var votes = await pokerDb.PokerVotes
            .Where(v => v.SessionId == sessionId)
            .ToListAsync(ct);

        var masked = session.State == PokerSessionState.Open;

        var voteDtos = votes
            .Select(v => new VoteDto(v.UserId, masked ? null : v.Value, v.VotedAt))
            .ToList();

        return new SessionDetailsDto(session.Id, session.StoryId, session.State.ToString(), voteDtos, deckValues.OrderBy(x => x).ToArray());
    }

    private static async Task<HashSet<string>> GetDeckValuesAsync(Guid teamId, ITeamsDbContext teamsDb, CancellationToken ct)
    {
        var settings = await teamsDb.TeamSettings.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);

        var valuesJson = settings?.DeckValuesJson;
        if (string.IsNullOrWhiteSpace(valuesJson))
        {
            return new HashSet<string>(DefaultDecks.Fibonacci);
        }

        try
        {
            var values = JsonSerializer.Deserialize<string[]>(valuesJson) ?? DefaultDecks.Fibonacci;
            return new HashSet<string>(values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()));
        }
        catch
        {
            return new HashSet<string>(DefaultDecks.Fibonacci);
        }
    }

    public sealed record VoteRequest(string Value);
    public sealed record FinalEstimateRequest(string Value);

    public sealed record SessionDto(Guid Id, Guid StoryId, string State, DateTimeOffset CreatedAt);
    public sealed record VoteDto(string UserId, string? Value, DateTimeOffset VotedAt);
    public sealed record SessionDetailsDto(Guid Id, Guid StoryId, string State, IReadOnlyList<VoteDto> Votes, IReadOnlyList<string> DeckValues);
    public sealed record ActiveSessionDto(Guid? SessionId, string? State);
    public sealed record ActiveSessionChangedDto(Guid StoryId, Guid? SessionId, string? State);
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

