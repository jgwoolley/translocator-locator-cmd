namespace Nf3t.VintageStory.Common;

/// <summary>A connection between two places a translocator links, for drawing on the map: <see cref="A"/> is a known
/// translocator; <see cref="B"/> the known translocator at the other end, or just where it leads when that one is not known.</summary>
public readonly record struct TranslocatorLink(SimplePos A, SimplePos B, bool BKnown);

public static class TranslocatorLinks
{
    /// <summary>An exit this close (blocks) to a known translocator counts as that translocator: the exit is where the player
    /// comes out, next to it.</summary>
    public const double SnapDistance = 5;

    /// <summary>
    /// The links between the known translocators, each once: a pair recorded from both ends (A leads to B and B back to A) is
    /// one link. A translocator whose exit is not known (not repaired, or not used yet) has none.
    /// </summary>
    public static IReadOnlyList<TranslocatorLink> Build(IReadOnlyDictionary<SimplePos, SimplePos?> known)
    {
        var links = new List<TranslocatorLink>();
        var seen = new HashSet<(SimplePos, SimplePos)>();
        foreach (var (pos, target) in known)
        {
            if (target is not { } exit) continue;
            var other = NearestKnown(known, exit);
            var end = other ?? exit;
            if (end == pos) continue;
            var key = Compare(pos, end) < 0 ? (pos, end) : (end, pos);
            if (!seen.Add(key)) continue;
            links.Add(new TranslocatorLink(pos, end, other != null));
        }
        return links;
    }

    /// <summary>The known translocator within <see cref="SnapDistance"/> of <paramref name="at"/> nearest to it, or null.</summary>
    public static SimplePos? NearestKnown(IReadOnlyDictionary<SimplePos, SimplePos?> known, SimplePos at)
    {
        SimplePos? best = null;
        var bestDistance = SnapDistance;
        foreach (var pos in known.Keys)
        {
            var d = pos.DistanceTo(at);
            if (d > bestDistance) continue;
            best = pos;
            bestDistance = d;
        }
        return best;
    }

    private static int Compare(SimplePos a, SimplePos b)
    {
        var c = a.X.CompareTo(b.X);
        if (c != 0) return c;
        c = a.Y.CompareTo(b.Y);
        return c != 0 ? c : a.Z.CompareTo(b.Z);
    }
}
