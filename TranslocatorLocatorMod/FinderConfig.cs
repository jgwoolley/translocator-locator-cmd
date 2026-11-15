namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>The server's settings, in <c>ModConfig/nf3ttranslocatorlocator.json</c>. The signal's shape is sent to each client with the
/// target, so the server decides it.</summary>
public class FinderConfig
{
    public const string FileName = "nf3ttranslocatorlocator.json";

    /// <summary>Broken translocators further than this (blocks, horizontally) are not sensed. Only explored land within the
    /// map regions loaded around players has translocators to find at all.</summary>
    public int SearchRadius { get; set; } = 3000;

    /// <summary>Seconds of searching one temporal gear gives (a full charge). The lantern only uses charge while it is held and
    /// searching.</summary>
    public double SecondsPerGear { get; set; } = 3600;

    /// <summary>Whether creative players use charge.</summary>
    public bool DrainInCreative { get; set; } = false;

    /// <summary>Worldgen structures that hold a translocator: the part of a generated structure's code after the last slash (vanilla
    /// translocators come with the "gates" structures).</summary>
    public List<string> StructureCodes { get; set; } = ["gates"];

    /// <summary>Half-width of the cone the signal answers to (degrees) at <see cref="FarDistance"/> or further…</summary>
    public double ConeFarDegrees { get; set; } = 60;

    /// <summary>…and at <see cref="NearDistance"/> or closer.</summary>
    public double ConeNearDegrees { get; set; } = 15;

    public double FarDistance { get; set; } = 500;

    public double NearDistance { get; set; } = 40;

    /// <summary>Within this many blocks an arrow points straight at the translocator (with Translocator Navigator).</summary>
    public double ArrowRange { get; set; } = 15;
}
