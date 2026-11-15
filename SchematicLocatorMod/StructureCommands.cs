#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace Nf3t.VintageStory.SchematicLocator;

/// <summary>
/// Commands over the structures worldgen has already placed. The game records every one it generates in its map region
/// (<see cref="IMapRegion.GeneratedStructures"/>: a box and a code such as <c>s-kitchen1.json/undergroundruin</c>), and saves
/// that with the world; these commands read it. Only regions loaded now (near players) are searched, and land nobody has visited
/// has no structures yet.
/// <para>
/// Named like Translocator Locator's searches (<c>.navtl</c> / <c>.listtl</c>):
/// </para>
/// <list type="bullet">
/// <item><c>.navstructure &lt;filter&gt; [radius]</c> (client): the nearest structures whose code matches the filter, in
/// Translocator Navigator's locations window with a route to each.</item>
/// <item><c>/liststructure</c> and <c>.liststructure &lt;filter&gt; [radius]</c>: the same in chat, nearest last.</item>
/// <item><c>/structures</c> and <c>.structures [radius]</c>: every kind of structure within the radius, how many and the
/// nearest.</item>
/// </list>
/// The server commands are admin only (<c>controlserver</c>): on a shared server they give away every ruin. The client commands
/// ask the server over the network (see <see cref="Answer"/>); the server setting
/// <see cref="SchematicLocatorConfig.StructureCommandsForEveryone"/> lets every player use those.
/// </summary>
public static class StructureCommands
{
    public const int DefaultRadius = 1000;
    private const int MaxListed = 25;
    /// <summary>Only loaded map regions are searched anyway; this keeps a client's request from asking for absurd radii.</summary>
    private const int MaxRadius = 100_000;

    public static void Register(ICoreServerAPI api)
    {
        var parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("structures")
            .WithDescription("Lists the kinds of generated structures near you (in loaded map regions): how many, and the nearest.")
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(parsers.OptionalInt("radius", DefaultRadius))
            .HandleWith(args => TextCommandResult.Success(Kinds(api, Origin(api, args.Caller), (int)args[0], "/liststructure")));
        api.ChatCommands.Create("liststructure")
            .WithDescription("Lists the nearest generated structures whose code matches a filter (part of the code, or a pattern with *) in chat, e.g. /liststructure shrine")
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(parsers.Word("filter"), parsers.OptionalInt("radius", DefaultRadius))
            .HandleWith(args =>
            {
                var result = Search(api, Origin(api, args.Caller), (string)args[0], (int)args[1], "/structures");
                var spawn = api.World.DefaultSpawnPosition;
                return TextCommandResult.Success(ChatText(result, (int)spawn.X, (int)spawn.Z));
            });
    }

    /// <summary>The answer to a client's <c>.structures</c> (empty filter), <c>.liststructure</c> or <c>.navstructure</c>, searched
    /// around the player.</summary>
    public static StructureQueryResult Answer(ICoreServerAPI api, IServerPlayer player, StructureQueryRequest request,
        SchematicLocatorConfig config)
    {
        if (!config.StructureCommandsForEveryone && !player.HasPrivilege(Privilege.controlserver))
            return new StructureQueryResult
            {
                Success = false,
                Text = "Only admins (controlserver privilege) can search structures on this server. " +
                       "The server setting StructureCommandsForEveryone in ModConfig/" + SchematicLocatorConfig.FileName +
                       " allows everyone.",
                ForNavigator = request.ForNavigator,
            };

        var from = player.Entity?.Pos.XYZ ?? api.World.DefaultSpawnPosition.XYZ;
        var radius = Math.Clamp(request.Radius <= 0 ? DefaultRadius : request.Radius, 1, MaxRadius);
        var filter = request.Filter.Trim();
        if (filter.Length == 0) return new StructureQueryResult { Success = true, Text = Kinds(api, from, radius, ".liststructure") };

        var result = Search(api, from, filter, radius, ".structures");
        result.ForNavigator = request.ForNavigator;
        return result;
    }

    private readonly record struct Found(GeneratedStructure Structure, double Distance, double Dx, double Dz);

    /// <summary>Generated structures in loaded regions within <paramref name="radius"/> blocks (horizontally) of
    /// <paramref name="from"/>, nearest first.</summary>
    private static List<Found> Near(ICoreServerAPI api, Vec3d from, int radius, out int regions)
    {
        var found = new List<Found>();
        var loaded = api.WorldManager.AllLoadedMapRegions.Values.ToArray();
        regions = loaded.Length;
        foreach (var region in loaded)
        {
            GeneratedStructure[] structures;
            lock (region.GeneratedStructures) structures = region.GeneratedStructures.ToArray();
            foreach (var s in structures)
            {
                var loc = s.Location;
                double dx = (loc.X1 + loc.X2) / 2.0 - from.X, dz = (loc.Z1 + loc.Z2) / 2.0 - from.Z;
                var distance = Math.Sqrt(dx * dx + dz * dz);
                if (distance <= radius) found.Add(new Found(s, distance, dx, dz));
            }
        }
        return found.OrderBy(f => f.Distance).ToList();
    }

    /// <summary>The structure part of a code: <c>s-kitchen1.json/undergroundruin</c> is <c>undergroundruin</c> (a structure
    /// with several schematics shows the file it picked before the slash).</summary>
    public static string Kind(string? code)
    {
        if (string.IsNullOrEmpty(code)) return "?";
        var slash = code.LastIndexOf('/');
        return slash >= 0 ? code[(slash + 1)..] : code;
    }

    private static bool Matches(string filter, GeneratedStructure s)
    {
        var code = s.Code ?? "";
        if (filter.Contains('*')) return WildcardUtil.Match(filter, code) || (s.Group != null && WildcardUtil.Match(filter, s.Group));
        return code.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
               (s.Group?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static Vec3d Origin(ICoreServerAPI api, Caller caller) =>
        caller.Pos ?? api.World.DefaultSpawnPosition.XYZ;

    /// <summary><c>.structures</c>: how many of each kind, and the nearest of each.</summary>
    private static string Kinds(ICoreServerAPI api, Vec3d from, int radius, string listCommand)
    {
        var found = Near(api, from, radius, out var regions);
        if (found.Count == 0)
            return $"No generated structures within {radius} blocks ({regions} map regions loaded).";

        var sb = new StringBuilder($"{found.Count} structures within {radius} blocks ({regions} map regions loaded):");
        foreach (var kind in found.GroupBy(f => Kind(f.Structure.Code)).OrderBy(g => g.First().Distance))
        {
            var nearest = kind.First();
            sb.Append($"\n{kind.Key}: {kind.Count()}, nearest {nearest.Distance:0}m {Direction(nearest.Dx, nearest.Dz)}");
        }
        sb.Append($"\nUse {listCommand} <name> for where they are.");
        return sb.ToString();
    }

    /// <summary>The structures matching <paramref name="filter"/>, nearest first (at most <see cref="MaxListed"/>), with what to say
    /// when there are none.</summary>
    private static StructureQueryResult Search(ICoreServerAPI api, Vec3d from, string filter, int radius, string kindsCommand)
    {
        var all = Near(api, from, radius, out var regions);
        var matching = all.Where(f => Matches(filter, f.Structure)).ToList();
        return new StructureQueryResult
        {
            Success = true,
            Filter = filter,
            Radius = radius,
            Total = matching.Count,
            Text = matching.Count == 0
                ? $"No generated structure matching '{filter}' within {radius} blocks ({regions} map regions loaded). " +
                  $"Only explored land has structures; try {kindsCommand} for the names."
                : "",
            Structures = matching.Take(MaxListed).Select(f =>
            {
                var loc = f.Structure.Location;
                return new FoundStructure
                {
                    Kind = Kind(f.Structure.Code),
                    Code = f.Structure.Code ?? "",
                    X = (loc.X1 + loc.X2) / 2,
                    Y = (loc.Y1 + loc.Y2) / 2,
                    Z = (loc.Z1 + loc.Z2) / 2,
                    Distance = (int)Math.Round(f.Distance),
                    Direction = Direction(f.Dx, f.Dz),
                };
            }).ToList(),
        };
    }

    /// <summary>
    /// A search's results for chat, as Translocator Locator's <c>.listtl</c> shows them: one line per structure, nearest last (so it
    /// ends up just above the input line), <c>[kind] at x, y, z (34m NE)</c> with x and z as the coordinates HUD shows them
    /// (relative to the world spawn at <paramref name="spawnX"/>, <paramref name="spawnZ"/>), then how many were found.
    /// </summary>
    public static string ChatText(StructureQueryResult result, int spawnX, int spawnZ)
    {
        if (result.Structures.Count == 0) return result.Text;
        var lines = Enumerable.Reverse(result.Structures).Select(s =>
            $"<font color=\"#e0c080\">[{s.Kind}]</font> at <strong>{s.X - spawnX}, {s.Y}, {s.Z - spawnZ} ({s.Distance}m {s.Direction})</strong>");
        return string.Join("\n", lines) + "\n" + FoundLine(result);
    }

    /// <summary>"Found 3 matching 'shrine' within 1000 blocks." (and how many are listed when not all).</summary>
    public static string FoundLine(StructureQueryResult result) =>
        $"Found {result.Total} matching '{result.Filter}' within {result.Radius} blocks" +
        (result.Total > result.Structures.Count ? $", the nearest {result.Structures.Count} listed." : ".");

    /// <summary>A compass direction for an offset (x east, z south).</summary>
    private static string Direction(double dx, double dz)
    {
        if (Math.Abs(dx) < 1 && Math.Abs(dz) < 1) return "here";
        string[] names = ["E", "SE", "S", "SW", "W", "NW", "N", "NE"];
        var angle = Math.Atan2(dz, dx);   // 0 east, +PI/2 south
        var index = (int)Math.Round(angle / (Math.PI / 4));
        return names[((index % 8) + 8) % 8];
    }
}
