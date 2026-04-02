using System.Text.Json;

namespace Scrumbly.Modules.Teams.Domain;

public sealed class TeamSettings
{
    public Guid TeamId { get; set; }

    public PlanningDeckType DeckType { get; set; } = PlanningDeckType.Fibonacci;

    /// <summary>
    /// JSON array of strings, ex: ["1","2","3","5","8"].
    /// </summary>
    public string DeckValuesJson { get; set; } = JsonSerializer.Serialize(DefaultDecks.Fibonacci);

    /// <summary>When true, developers may assign a story to themselves (and unassign if currently assigned to them).</summary>
    public bool SelfAssignStories { get; set; } = true;

    public bool DevCanEditTitle { get; set; }

    public bool DevCanEditDescription { get; set; }

    public bool DevCanEditStatus { get; set; }
}

public static class DefaultDecks
{
    public static readonly string[] Fibonacci = ["1", "2", "3", "5", "8", "13", "21"];
    public static readonly string[] PowersOfTwo = ["1", "2", "4", "8", "16", "32"];
    public static readonly string[] Tshirt = ["XS", "S", "M", "L", "XL"];
}

