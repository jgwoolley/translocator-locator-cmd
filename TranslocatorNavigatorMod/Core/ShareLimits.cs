namespace Nf3t.VintageStory.Common;

/// <summary>Limits both sides of translocator sharing agree on.</summary>
public static class ShareLimits
{
    /// <summary>A request that is not answered is dropped after this long (milliseconds). The same player can't be asked again
    /// before, answered with no or not, so that nobody can be flooded with requests.</summary>
    public const long RequestLifetimeMs = 120_000;

    /// <summary>After a yes, the lists have to be sent within this long (milliseconds).</summary>
    public const long TransferLifetimeMs = 60_000;

    /// <summary>A list is sent in packets of at most this many translocators.</summary>
    public const int EntriesPerPacket = 500;

    /// <summary>The longest list that can be shared.</summary>
    public const int MaxEntries = 50_000;
}
