using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using Scrumbly.Modules.PlanningPoker.Application;
using Scrumbly.Modules.Stories.Application;
using Scrumbly.Modules.Teams.Application;

namespace Scrumbly.Modules.PlanningPoker.Realtime;

[Authorize]
public sealed class PokerHub(
    IPlanningPokerDbContext pokerDb,
    IStoriesDbContext storiesDb,
    ITeamsDbContext teamsDb) : Hub
{
    private static readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> ParticipantsBySession = new();
    private static readonly ConcurrentDictionary<string, (Guid SessionId, string UserId)> SessionByConnection = new();

    public async Task JoinTeam(Guid teamId)
    {
        var ct = Context.ConnectionAborted;
        var userId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new HubException("Missing user id.");
        }

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (!isMember)
        {
            throw new HubException("Forbidden.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, TeamGroupName(teamId), ct);
    }

    public Task LeaveTeam(Guid teamId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, TeamGroupName(teamId), Context.ConnectionAborted);

    public async Task JoinSession(Guid sessionId)
    {
        var ct = Context.ConnectionAborted;
        var userId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new HubException("Missing user id.");
        }

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            throw new HubException("Session not found.");
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            throw new HubException("Story not found.");
        }

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (!isMember)
        {
            throw new HubException("Forbidden.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(sessionId), ct);

        var set = ParticipantsBySession.GetOrAdd(sessionId, _ => new ConcurrentDictionary<string, byte>());
        set[userId] = 0;
        SessionByConnection[Context.ConnectionId] = (sessionId, userId);

        await Clients.Group(GroupName(sessionId)).SendAsync("participantsUpdated", new ParticipantsUpdatedDto(set.Keys.ToArray()), ct);
    }

    public Task LeaveSession(Guid sessionId)
    {
        var ct = Context.ConnectionAborted;
        var userId = Context.UserIdentifier ?? string.Empty;

        if (ParticipantsBySession.TryGetValue(sessionId, out var set) && !string.IsNullOrWhiteSpace(userId))
        {
            set.TryRemove(userId, out _);
        }

        SessionByConnection.TryRemove(Context.ConnectionId, out _);

        _ = Clients.Group(GroupName(sessionId)).SendAsync(
            "participantsUpdated",
            new ParticipantsUpdatedDto((ParticipantsBySession.TryGetValue(sessionId, out var s) ? s.Keys.ToArray() : Array.Empty<string>())),
            ct);

        return Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(sessionId), ct);
    }

    public async Task<string[]> GetParticipants(Guid sessionId)
    {
        var ct = Context.ConnectionAborted;
        var userId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new HubException("Missing user id.");
        }

        var session = await pokerDb.PokerSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
        {
            throw new HubException("Session not found.");
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == session.StoryId, ct);
        if (story is null)
        {
            throw new HubException("Story not found.");
        }

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (!isMember)
        {
            throw new HubException("Forbidden.");
        }

        return ParticipantsBySession.TryGetValue(sessionId, out var set)
            ? set.Keys.ToArray()
            : Array.Empty<string>();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (SessionByConnection.TryRemove(Context.ConnectionId, out var data))
        {
            if (ParticipantsBySession.TryGetValue(data.SessionId, out var set))
            {
                set.TryRemove(data.UserId, out _);
                await Clients.Group(GroupName(data.SessionId))
                    .SendAsync("participantsUpdated", new ParticipantsUpdatedDto(set.Keys.ToArray()), CancellationToken.None);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public static string GroupName(Guid sessionId) => $"poker:{sessionId:D}";
    public static string TeamGroupName(Guid teamId) => $"team:{teamId:D}";

    public sealed record ParticipantsUpdatedDto(string[] UserIds);
}

