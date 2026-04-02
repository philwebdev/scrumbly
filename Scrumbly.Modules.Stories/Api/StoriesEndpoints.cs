using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Stories.Application;
using Scrumbly.Modules.Stories.Domain;
using Scrumbly.Modules.Teams.Application;
using Scrumbly.Modules.Teams.Domain;

namespace Scrumbly.Modules.Stories.Api;

public static class StoriesEndpoints
{
    public static IEndpointRouteBuilder MapStoriesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stories/{storyId:guid}", GetByIdAsync)
            .WithTags("Stories")
            .RequireAuthorization();

        var group = app.MapGroup("/api/teams/{teamId:guid}/stories")
            .WithTags("Stories")
            .RequireAuthorization();

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPatch("/{storyId:guid}", UpdateStoryAsync);

        var storyGroup = app.MapGroup("/api/stories/{storyId:guid}")
            .WithTags("Stories")
            .RequireAuthorization();
        storyGroup.MapGet("/tasks", ListTasksAsync);
        storyGroup.MapPost("/tasks", CreateTaskAsync);
        storyGroup.MapPatch("/tasks/{taskId:guid}", UpdateTaskAsync);
        storyGroup.MapDelete("/tasks/{taskId:guid}", DeleteTaskAsync);

        return app;
    }

    private static async Task<IResult> GetByIdAsync(
        Guid storyId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (!isMember)
        {
            return Results.Forbid();
        }

        return Results.Ok(new StoryDto(story.Id, story.TeamId, story.Title, story.Description, story.Status.ToString(), story.EstimateValue, story.AssigneeUserId));
    }

    private static async Task<IResult> ListAsync(
        Guid teamId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (!isMember)
        {
            return Results.Forbid();
        }

        var items = await storiesDb.Stories
            .Where(s => s.TeamId == teamId)
            .OrderByDescending(s => s.Id)
            .Select(s => new StoryDto(s.Id, s.TeamId, s.Title, s.Description, s.Status.ToString(), s.EstimateValue, s.AssigneeUserId))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> CreateAsync(
        Guid teamId,
        CreateStoryRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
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

        var story = new Story
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Status = StoryStatus.Backlog,
        };

        storiesDb.Stories.Add(story);
        await storiesDb.SaveChangesAsync(ct);

        return Results.Created($"/api/stories/{story.Id}", new StoryDto(story.Id, story.TeamId, story.Title, story.Description, story.Status.ToString(), story.EstimateValue, story.AssigneeUserId));
    }

    private static async Task<IResult> UpdateStoryAsync(
        Guid teamId,
        Guid storyId,
        UpdateStoryRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.UserId == userId, ct);
        if (membership is null)
        {
            return Results.Forbid();
        }

        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId && s.TeamId == teamId, ct);
        if (story is null)
        {
            return Results.NotFound();
        }

        if (!HasAnyStoryUpdate(request))
        {
            return Results.BadRequest(new { message = "No changes." });
        }

        if (membership.Role == TeamRole.ScrumMaster)
        {
            return await ApplyStoryPatchAsync(story, teamId, request, teamsDb, storiesDb, ct);
        }

        if (membership.Role != TeamRole.Developer)
        {
            return Results.Forbid();
        }

        var settings = await teamsDb.TeamSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
        var selfAssignStories = settings?.SelfAssignStories ?? true;
        var devCanEditTitle = settings?.DevCanEditTitle ?? false;
        var devCanEditDescription = settings?.DevCanEditDescription ?? false;
        var devCanEditStatus = settings?.DevCanEditStatus ?? false;

        if (request.Title is not null && !devCanEditTitle)
        {
            return Results.Forbid();
        }

        if (request.Description is not null && !devCanEditDescription)
        {
            return Results.Forbid();
        }

        if (request.Status is not null && !devCanEditStatus)
        {
            return Results.Forbid();
        }

        if (request.AssigneeUserId is not null)
        {
            if (!selfAssignStories)
            {
                return Results.Forbid();
            }

            var targetUserId = string.IsNullOrWhiteSpace(request.AssigneeUserId) ? null : request.AssigneeUserId.Trim();
            if (targetUserId is null)
            {
                if (story.AssigneeUserId != userId)
                {
                    return Results.Forbid();
                }
            }
            else if (targetUserId != userId)
            {
                return Results.Forbid();
            }
            else
            {
                var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == targetUserId, ct);
                if (!isMember)
                {
                    return Results.BadRequest(new { message = "Assignee is not a team member." });
                }
            }
        }

        return await ApplyStoryPatchAsync(story, teamId, request, teamsDb, storiesDb, ct);
    }

    private static bool HasAnyStoryUpdate(UpdateStoryRequest request) =>
        request.Title is not null
        || request.Status is not null
        || request.AssigneeUserId is not null
        || request.Description is not null;

    private static async Task<IResult> ApplyStoryPatchAsync(
        Story story,
        Guid teamId,
        UpdateStoryRequest request,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        if (request.Title is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 2)
            {
                return Results.BadRequest(new { message = "Title must be at least 2 characters." });
            }

            story.Title = request.Title.Trim();
        }

        if (request.Status is not null)
        {
            if (!Enum.TryParse<StoryStatus>(request.Status, ignoreCase: true, out var parsed))
            {
                return Results.BadRequest(new { message = "Invalid status." });
            }

            story.Status = parsed;
        }

        if (request.AssigneeUserId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.AssigneeUserId))
            {
                story.AssigneeUserId = null;
            }
            else
            {
                var assigneeId = request.AssigneeUserId.Trim();
                var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == assigneeId, ct);
                if (!isMember)
                {
                    return Results.BadRequest(new { message = "Assignee is not a team member." });
                }

                story.AssigneeUserId = assigneeId;
            }
        }

        if (request.Description is not null)
        {
            story.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        }

        await storiesDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ListTasksAsync(
        Guid storyId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null) return Results.NotFound();

        var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (!isMember) return Results.Forbid();

        var tasks = await storiesDb.StoryTasks
            .Where(t => t.StoryId == storyId)
            .Select(t => new { t.Id, t.StoryId, t.Title, t.IsDone, t.AssigneeUserId, t.SortOrder, t.CreatedAt })
            .ToListAsync(ct);

        // SQLite provider can't ORDER BY DateTimeOffset reliably; order in-memory.
        var ordered = tasks
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedAt)
            .Select(t => new StoryTaskDto(t.Id, t.StoryId, t.Title, t.IsDone, t.AssigneeUserId, t.SortOrder))
            .ToList();

        return Results.Ok(ordered);
    }

    private static async Task<IResult> CreateTaskAsync(
        Guid storyId,
        CreateTaskRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null) return Results.NotFound();

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster) return Results.Forbid();

        var maxOrder = await storiesDb.StoryTasks.Where(t => t.StoryId == storyId).Select(t => (int?)t.SortOrder).MaxAsync(ct) ?? 0;

        var task = new StoryTask
        {
            Id = Guid.NewGuid(),
            StoryId = storyId,
            Title = request.Title.Trim(),
            IsDone = false,
            SortOrder = maxOrder + 1,
        };

        storiesDb.StoryTasks.Add(task);
        await storiesDb.SaveChangesAsync(ct);

        return Results.Created($"/api/stories/{storyId}/tasks/{task.Id}",
            new StoryTaskDto(task.Id, task.StoryId, task.Title, task.IsDone, task.AssigneeUserId, task.SortOrder));
    }

    private static async Task<IResult> UpdateTaskAsync(
        Guid storyId,
        Guid taskId,
        UpdateTaskRequest request,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null) return Results.NotFound();

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster) return Results.Forbid();

        var task = await storiesDb.StoryTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.StoryId == storyId, ct);
        if (task is null) return Results.NotFound();

        if (request.Title is not null)
        {
            task.Title = request.Title.Trim();
        }
        if (request.IsDone is not null)
        {
            task.IsDone = request.IsDone.Value;
        }
        if (request.SortOrder is not null)
        {
            task.SortOrder = request.SortOrder.Value;
        }
        if (request.AssigneeUserId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.AssigneeUserId))
            {
                task.AssigneeUserId = null;
            }
            else
            {
                var isMember = await teamsDb.TeamMembers.AnyAsync(m => m.TeamId == story.TeamId && m.UserId == request.AssigneeUserId, ct);
                if (!isMember)
                {
                    return Results.BadRequest(new { message = "Assignee is not a team member." });
                }
                task.AssigneeUserId = request.AssigneeUserId;
            }
        }

        await storiesDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteTaskAsync(
        Guid storyId,
        Guid taskId,
        ClaimsPrincipal principal,
        ITeamsDbContext teamsDb,
        IStoriesDbContext storiesDb,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();
        var story = await storiesDb.Stories.FirstOrDefaultAsync(s => s.Id == storyId, ct);
        if (story is null) return Results.NotFound();

        var membership = await teamsDb.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == story.TeamId && m.UserId == userId, ct);
        if (membership is null || membership.Role != TeamRole.ScrumMaster) return Results.Forbid();

        var task = await storiesDb.StoryTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.StoryId == storyId, ct);
        if (task is null) return Results.NotFound();

        storiesDb.StoryTasks.Remove(task);
        await storiesDb.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    public sealed record CreateStoryRequest(string Title, string? Description);
    public sealed record UpdateStoryRequest(string? Title, string? Status, string? AssigneeUserId, string? Description);
    public sealed record StoryDto(Guid Id, Guid TeamId, string Title, string? Description, string Status, string? EstimateValue, string? AssigneeUserId);

    public sealed record CreateTaskRequest(string Title);
    public sealed record UpdateTaskRequest(string? Title, bool? IsDone, string? AssigneeUserId, int? SortOrder);
    public sealed record StoryTaskDto(Guid Id, Guid StoryId, string Title, bool IsDone, string? AssigneeUserId, int SortOrder);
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

