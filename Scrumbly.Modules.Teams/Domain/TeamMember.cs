namespace Scrumbly.Modules.Teams.Domain;

public sealed class TeamMember
{
    public Guid TeamId { get; set; }
    public string UserId { get; set; } = "";

    public TeamRole Role { get; set; }
}

