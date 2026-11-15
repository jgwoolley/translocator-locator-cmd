using Newtonsoft.Json;

namespace Nf3t.VintageStory.TranslocatorLocatorCmd;

/// <summary>A kind of block to find: every block whose code starts with <see cref="StartsWith"/>, shown in
/// <see cref="Color"/> in chat, and found by the searches whose keyword is among its <see cref="Keywords"/>.</summary>
public class BlockSelector
{
    public BlockSelector()
    {
    }

    [JsonConstructor]
    public BlockSelector(string startsWith, string color, string[] keywords)
    {
        StartsWith = startsWith;
        Color = color;
        Keywords = keywords;
    }

    [JsonProperty] public string StartsWith { get; set; } = "";
    [JsonProperty] public string Color { get; set; } = "";
    [JsonProperty] public string[] Keywords { get; set; } = new string[] { };
}
