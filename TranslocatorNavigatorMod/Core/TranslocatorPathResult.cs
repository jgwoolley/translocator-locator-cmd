using System.Collections.ObjectModel;

namespace Nf3t.VintageStory.Common;

/// <summary>
/// The shortest route from a start to a goal, walking in straight lines and using known translocators as free jumps.
/// <para>
/// A plain Dijkstra search over the places a route can pass through: the start, both ends of every translocator with a
/// known target, and the goal. From any of them the player can walk to the goal, or walk to a translocator and come out at
/// its other end (both directions, even if only one end was recorded). The graph is never stored: with a few hundred
/// translocators the O(n²) search takes well under a millisecond.
/// </para>
/// <para>Each walk is truncated to whole blocks, so the total is the sum of the truncated walks.</para>
/// </summary>
public class TranslocatorPathResult
{
    private readonly SimplePos _goalPos;
    private readonly SimplePos _startPos;

    public TranslocatorPathResult(IReadOnlyDictionary<SimplePos, SimplePos?> translocators, SimplePos startPos,
        SimplePos goalPos)
    {
        _startPos = startPos;
        _goalPos = goalPos;

        // Every jump (entrance → exit) in both directions, without duplicates.
        var jumps = new HashSet<(SimplePos Entrance, SimplePos Exit)>();
        foreach (var (src, target) in translocators)
        {
            if (target is not { } dst || src == dst) continue;
            jumps.Add((src, dst));
            jumps.Add((dst, src));
        }

        // Places to stand: 0 is the start, then each translocator exit. The goal is reached by a final walk.
        var places = new List<SimplePos> { startPos };
        var index = new Dictionary<SimplePos, int> { [startPos] = 0 };
        var jumpList = new List<(SimplePos Entrance, int Exit)>();
        foreach (var (entrance, exit) in jumps)
        {
            if (!index.TryGetValue(exit, out var i))
            {
                i = places.Count;
                places.Add(exit);
                index[exit] = i;
            }

            jumpList.Add((entrance, i));
        }

        var n = places.Count;
        var dist = new long[n];
        var prev = new int[n];
        var via = new SimplePos?[n]; // the entrance used to arrive at a place, null for the start
        var done = new bool[n];
        Array.Fill(dist, long.MaxValue);
        Array.Fill(prev, -1);
        dist[0] = 0;

        var goalDist = long.MaxValue;
        var goalFrom = -1;

        for (var round = 0; round < n; round++)
        {
            var u = -1;
            for (var i = 0; i < n; i++)
                if (!done[i] && dist[i] != long.MaxValue && (u < 0 || dist[i] < dist[u]))
                    u = i;
            // Every place left is further than the best route found to the goal (or unreachable).
            if (u < 0 || dist[u] >= goalDist) break;
            done[u] = true;

            var here = places[u];
            var toGoal = dist[u] + Walk(here, goalPos);
            if (toGoal < goalDist)
            {
                goalDist = toGoal;
                goalFrom = u;
            }

            foreach (var (entrance, exit) in jumpList)
            {
                if (done[exit]) continue;
                var d = dist[u] + Walk(here, entrance);
                if (d >= dist[exit]) continue;
                dist[exit] = d;
                prev[exit] = u;
                via[exit] = entrance;
            }
        }

        TotalDistance = goalDist;
        Path = BuildPath(places, prev, via, goalFrom, goalPos).AsReadOnly();
    }

    /// <summary>The route as positions: the start, the entrance and exit of each translocator used, and the goal.</summary>
    public ReadOnlyCollection<SimplePos> Path { get; }

    private long TotalDistance { get; }

    private static long Walk(SimplePos a, SimplePos b)
    {
        return (int)a.DistanceTo(b);
    }

    private static List<SimplePos> BuildPath(List<SimplePos> places, int[] prev, SimplePos?[] via, int last,
        SimplePos goal)
    {
        var reversed = new List<SimplePos> { goal };
        for (var i = last; i >= 0; i = prev[i])
        {
            reversed.Add(places[i]);
            if (via[i] is { } entrance) reversed.Add(entrance);
        }

        reversed.Reverse();

        // Standing on a translocator or the goal adds a zero-length walk; drop the repeated position.
        var path = new List<SimplePos>(reversed.Count);
        foreach (var pos in reversed)
            if (path.Count == 0 || path[^1] != pos)
                path.Add(pos);
        return path;
    }

    public long GetBirdsEyeDistance()
    {
        return (long)_startPos.DistanceTo(_goalPos);
    }

    public long GetTotalDistance()
    {
        return TotalDistance;
    }

    /// <summary>Always true: walking straight to the goal is a route. Kept for callers of the old graph search.</summary>
    public bool IsFounded()
    {
        return true;
    }

    public SimplePos? GetNextStep()
    {
        if (Path.Count <= 1) return null;
        return Path[1];
    }
}
