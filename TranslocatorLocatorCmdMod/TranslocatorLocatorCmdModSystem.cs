#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Nf3t.VintageStory.Common;
using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Nf3t.VintageStory.TranslocatorLocatorCmd;

/// <summary>
/// Scans the loaded blocks around the player. Every search has two commands: <c>.navX</c> lists the results in Translocator
/// Navigator's locations window, with a button to route to each one, and <c>.listX</c> lists them in chat. Found
/// translocators are recorded in the Navigator's store, so its routes can use them.
/// </summary>
public class TranslocatorLocatorCmdModSystem : ModSystem
{
    /// <summary>Prefix of the command that shows the results in the Navigator window.</summary>
    public const string NavPrefix = "nav";

    /// <summary>Prefix of the command that lists the results in chat.</summary>
    public const string ListPrefix = "list";

    private TranslocatorNavigatorModSystem navigator = null!;

    public override bool ShouldLoad(EnumAppSide side)
    {
        return side == EnumAppSide.Client;
    }

    // After Translocator Navigator (0.05), which sets up the translocator store in its StartClientSide.
    public override double ExecuteOrder()
    {
        return 0.2;
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        navigator = api.ModLoader.GetModSystem<TranslocatorNavigatorModSystem>();
        var config = Nf3tConfig.Load(api);

        RegisterSearch(api, config, "tl", "Finds nearby translocators.",
            radius => FindTranslocators(api, radius));

        foreach (var command in config.Commands)
        {
            var selectors = config.Selectors
                .Where(s => s.Keywords != null && !string.IsNullOrEmpty(command.Keyword) &&
                            s.Keywords.Contains(command.Keyword) && !string.IsNullOrEmpty(s.StartsWith))
                .ToList();
            RegisterSearch(api, config, Nf3tConfig.SearchName(command.Name), command.Description,
                radius => FindBlocks(api, radius, selectors, command.ClosestOnly));
        }
    }

    private void RegisterSearch(ICoreClientAPI api, Nf3tConfig config, string stem, string description,
        System.Func<int, List<FoundBlock>?> search)
    {
        if (string.IsNullOrWhiteSpace(stem)) return;

        api.ChatCommands.Create(NavPrefix + stem)
            .WithDescription(description + " Lists them in the Translocator Navigator window, with a route to each.")
            .WithArgs(api.ChatCommands.Parsers.OptionalInt("radius", config.DefaultSearchRadius))
            .HandleWith(args =>
            {
                var radius = (int)args[0];
                var found = search(radius);
                if (found == null) return TextCommandResult.Error("Player not found.");
                return ShowInNavigator(NavPrefix + stem, found, radius);
            });

        api.ChatCommands.Create(ListPrefix + stem)
            .WithDescription(description + " Lists them in chat.")
            .WithArgs(api.ChatCommands.Parsers.OptionalInt("radius", config.DefaultSearchRadius))
            .HandleWith(args =>
            {
                var radius = (int)args[0];
                var found = search(radius);
                if (found == null) return TextCommandResult.Error("Player not found.");
                return ShowInChat(api, found, radius);
            });
    }

    private List<FoundBlock>? FindTranslocators(ICoreClientAPI api, int radius)
    {
        var context = navigator.Context;
        return Scan(api, radius, (block, pos) =>
        {
            var blockPath = block.Code?.Path;
            if (string.IsNullOrEmpty(blockPath) || !blockPath.StartsWith("statictranslocator")) return null;

            var repaired = blockPath.StartsWith("statictranslocator-normal");
            SimplePos? destination = null;
            if (block is BlockStaticTranslocator translocatorBlock)
            {
                repaired = translocatorBlock.Repaired;
                if (api.World.BlockAccessor.GetBlockEntity(pos) is BlockEntityStaticTranslocator { TargetLocation: { } target })
                    destination = new SimplePos(target.X, target.Y, target.Z);
            }

            var source = new SimplePos(pos.X, pos.Y, pos.Z);
            if (context != null)
            {
                context.AddTranslocator(source, destination);
                if (destination != null) context.AddTranslocator(destination.Value, source);
            }

            return new FoundBlock(GetBlockName(block, api.World, pos), source, repaired ? "green" : "red", destination);
        });
    }

    private static List<FoundBlock>? FindBlocks(ICoreClientAPI api, int radius, List<BlockSelector> selectors,
        bool closestOnly)
    {
        var found = Scan(api, radius, (block, pos) =>
        {
            var blockPath = block.Code?.Path;
            if (string.IsNullOrEmpty(blockPath)) return null;
            var selector = selectors.FirstOrDefault(s => blockPath.StartsWith(s.StartsWith));
            if (selector == null) return null;
            return new FoundBlock(GetBlockName(block, api.World, pos), new SimplePos(pos.X, pos.Y, pos.Z),
                string.IsNullOrEmpty(selector.Color) ? "white" : selector.Color);
        });
        if (found == null || !closestOnly) return found;

        var player = PlayerPos(api);
        return found.GroupBy(f => f.Name)
            .Select(group => group.OrderBy(f => f.Pos.DistanceTo(player)).First() with { Count = group.Count() })
            .ToList();
    }

    /// <summary>The blocks <paramref name="match"/> picks out within <paramref name="radius"/> of the player, nearest
    /// first. Null when there is no player.</summary>
    private static List<FoundBlock>? Scan(ICoreClientAPI api, int radius, System.Func<Block, BlockPos, FoundBlock?> match)
    {
        if (api.World?.Player?.Entity == null) return null;

        var playerPos = api.World.Player.Entity.Pos.AsBlockPos;
        var results = new List<FoundBlock>();
        api.World.BlockAccessor.SearchBlocks(playerPos.AddCopy(-radius, -radius, -radius),
            playerPos.AddCopy(radius, radius, radius), (block, pos) =>
            {
                if (block != null && match(block, pos) is { } found) results.Add(found);
                return true;
            });

        var player = PlayerPos(api);
        return results.OrderBy(f => f.Pos.DistanceTo(player)).ToList();
    }

    private TextCommandResult ShowInChat(ICoreClientAPI api, List<FoundBlock> found, int radius)
    {
        if (found.Count == 0) return TextCommandResult.Success($"Not found within {radius} blocks.");

        var spawn = SpawnPos(api);
        var player = PlayerPos(api);
        // Nearest last, so it ends up just above the input line.
        var lines = Enumerable.Reverse(found).Select(f =>
        {
            var count = f.Count > 1 ? $"x{f.Count} " : "";
            var leadsTo = f.Destination is { } d ? $" to {d.ToRelativeString(spawn, player)}" : "";
            return $"<font color=\"{f.Color}\">{count}[{f.Name}]</font> " +
                   $"at <strong>{f.Pos.ToRelativeString(spawn, player)}{leadsTo}</strong>";
        });
        api.ShowChatMessage(string.Join("\n", lines));
        return TextCommandResult.Success($"Found {found.Count} within {radius} blocks.");
    }

    private TextCommandResult ShowInNavigator(string commandName, List<FoundBlock> found, int radius)
    {
        var spawn = navigator.Context?.DefaultSpawnPosition ?? default;
        var locations = found.Select(f =>
        {
            var detail = new List<string>();
            if (f.Count > 1) detail.Add($"x{f.Count}");
            if (f.Destination is { } d) detail.Add($"leads to {d.ToRelativeString(spawn)}");
            return new NavigatorLocation(f.Name, f.Pos, detail.Count == 0 ? null : string.Join(", ", detail));
        }).ToList();
        navigator.ShowLocations($".{commandName} within {radius} blocks", locations);
        return TextCommandResult.Success();
    }

    private static SimplePos PlayerPos(ICoreClientAPI api)
    {
        var pos = api.World.Player.Entity.Pos.AsBlockPos;
        return new SimplePos(pos.X, pos.Y, pos.Z);
    }

    private static SimplePos SpawnPos(ICoreClientAPI api)
    {
        var pos = api.World.DefaultSpawnPosition?.AsBlockPos ?? api.World.Player.Entity.Pos.AsBlockPos;
        return new SimplePos(pos.X, pos.Y, pos.Z);
    }

    private static string GetBlockName(Block block, IClientWorldAccessor world, BlockPos pos)
    {
        try
        {
            return block.GetPlacedBlockName(world, pos);
        }
        catch (Exception e)
        {
            world.Logger.Error(e);
            return block.Code?.Path ?? block.Code?.ToString() ?? "unknown-block";
        }
    }

    /// <summary>A block a search found.</summary>
    /// <param name="Color">Chat color (VTML), from the selector; for translocators green when repaired, red when not.</param>
    /// <param name="Destination">Where a translocator leads, when known.</param>
    /// <param name="Count">How many blocks of this name were found, when only the nearest of each is listed.</param>
    private sealed record FoundBlock(string Name, SimplePos Pos, string Color, SimplePos? Destination = null, int Count = 1);
}
