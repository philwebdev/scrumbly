namespace Scrumbly.Modules.Workspaces.Domain;

public sealed class Workspace
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";

    public string CreatedByUserId { get; set; } = "";
}

