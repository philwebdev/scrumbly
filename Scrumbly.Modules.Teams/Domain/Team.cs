namespace Scrumbly.Modules.Teams.Domain;

public sealed class Team
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = "";
}

