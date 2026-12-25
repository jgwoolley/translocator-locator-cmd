namespace Nf3t.VintageStory.Common;

public enum MergeResult
{
    /// <summary>Nothing new: what was known already is kept.</summary>
    Unchanged,

    /// <summary>The translocator was not known.</summary>
    Added,

    /// <summary>The translocator was known, but not where it leads.</summary>
    Linked
}

/// <summary>Adding translocators known elsewhere (another game instance's file, another player) to the known ones.</summary>
public static class TranslocatorMerge
{
    /// <summary>Adds <paramref name="entry"/> if it tells something new. What is known already always wins: a known destination is
    /// never replaced, by another one or by "unknown".</summary>
    public static MergeResult Merge(IDictionary<SimplePos, SimplePos?> known, TranslocatorEntry entry)
    {
        if (!known.TryGetValue(entry.Position, out var existing))
        {
            known[entry.Position] = entry.TargetLocation;
            return MergeResult.Added;
        }

        if (existing != null || entry.TargetLocation == null) return MergeResult.Unchanged;
        known[entry.Position] = entry.TargetLocation;
        return MergeResult.Linked;
    }

    /// <summary>Whether an entry from another player can be a translocator in a world of this size (blocks): both ends are
    /// inside it.</summary>
    public static bool IsInside(TranslocatorEntry entry, SimplePos mapSize)
    {
        return IsInside(entry.Position, mapSize) &&
               (entry.TargetLocation is not { } target || IsInside(target, mapSize));
    }

    private static bool IsInside(SimplePos pos, SimplePos mapSize)
    {
        return pos.X >= 0 && pos.Y >= 0 && pos.Z >= 0 && pos.X < mapSize.X && pos.Y < mapSize.Y && pos.Z < mapSize.Z;
    }
}
