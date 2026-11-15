#nullable enable

namespace Nf3t.VintageStory.SchematicLocator;

/// <summary>Server settings, in <c>ModConfig/SchematicLocator.json</c>.</summary>
public class SchematicLocatorConfig
{
    public const string FileName = "SchematicLocator.json";

    /// <summary>Lets every player use <c>.structures</c>, <c>.liststructure</c> and <c>.navstructure</c>; otherwise only players with the
    /// <c>controlserver</c> privilege. Off by default: they show where every generated ruin near you is.</summary>
    public bool StructureCommandsForEveryone { get; set; }
}
