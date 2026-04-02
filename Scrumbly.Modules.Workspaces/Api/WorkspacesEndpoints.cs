using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Workspaces.Application;
using Scrumbly.Modules.Workspaces.Domain;

namespace Scrumbly.Modules.Workspaces.Api;

public static class WorkspacesEndpoints
{
    public static IEndpointRouteBuilder MapWorkspacesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workspaces")
            .WithTags("Workspaces")
            .RequireAuthorization();

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPatch("/{workspaceId:guid}", UpdateAsync);

        return app;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, IWorkspacesDbContext db, CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var items = await db.Workspaces
            .Where(w => w.CreatedByUserId == userId)
            .OrderBy(w => w.Name)
            .Select(w => new WorkspaceDto(w.Id, w.Name))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> CreateAsync(
        CreateWorkspaceRequest request,
        ClaimsPrincipal principal,
        IWorkspacesDbContext db,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            CreatedByUserId = userId,
        };

        db.Workspaces.Add(workspace);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/workspaces/{workspace.Id}", new WorkspaceDto(workspace.Id, workspace.Name));
    }

    private static async Task<IResult> UpdateAsync(
        Guid workspaceId,
        UpdateWorkspaceRequest request,
        ClaimsPrincipal principal,
        IWorkspacesDbContext db,
        CancellationToken ct)
    {
        var userId = principal.GetRequiredUserId();

        var workspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == workspaceId && w.CreatedByUserId == userId, ct);
        if (workspace is null) return Results.NotFound();

        if (request.Name is null)
        {
            return Results.BadRequest(new { message = "Missing name." });
        }
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
        {
            return Results.BadRequest(new { message = "Name must be at least 2 characters." });
        }

        workspace.Name = request.Name.Trim();
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    public sealed record CreateWorkspaceRequest(string Name);
    public sealed record UpdateWorkspaceRequest(string? Name);
    public sealed record WorkspaceDto(Guid Id, string Name);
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

