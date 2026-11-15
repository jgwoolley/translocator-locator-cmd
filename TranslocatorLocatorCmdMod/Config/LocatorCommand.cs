using Newtonsoft.Json;

namespace Nf3t.VintageStory.TranslocatorLocatorCmd;

/// <summary>A search: <see cref="Name"/> "ore" makes the commands <c>.navore</c> (Translocator Navigator's window) and
/// <c>.listore</c> (chat), finding the blocks of every selector with the keyword <see cref="Keyword"/>.</summary>
public class LocatorCommand
{
    public LocatorCommand()
    {
    }

    [JsonConstructor]
    public LocatorCommand(string name, string description, bool closestOnly, string keyword)
    {
        Name = name;
        Description = description;
        ClosestOnly = closestOnly;
        Keyword = keyword;
    }

    /// <summary>The search's name, without a prefix: the commands are <c>.nav</c> and <c>.list</c> followed by it.</summary>
    [JsonProperty] public string Name { get; set; } = "";
    [JsonProperty] public string Description { get; set; } = "";
    /// <summary>Only the nearest block of each name (with how many there are), rather than every one.</summary>
    [JsonProperty] public bool ClosestOnly { get; set; } = true;
    [JsonProperty] public string Keyword { get; set; } = "";
}
