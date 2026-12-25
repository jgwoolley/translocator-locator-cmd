using System.Diagnostics;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// Once the server runs: loads the chunks, places the job's blocks, takes its pictures and shuts the server down. Does nothing
/// unless render.sh started the server (the job and output folder come from environment variables).
/// </summary>
public class HeadlessRenderModSystem : ModSystem
{
    private const int ChunkSize = 32;
    private const string LogPrefix = "[headlessrender] ";
    private static readonly string? JobFile = Environment.GetEnvironmentVariable("HEADLESS_RENDER_JOB");
    private static readonly string OutputDir = Environment.GetEnvironmentVariable("HEADLESS_RENDER_OUT") ?? ".";

    private readonly Dictionary<Block, IDictionary<string, CompositeTexture>> textures = [];
    private ICoreServerAPI api = null!;
    private RenderJob job = null!;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server && JobFile != null;

    /// <summary>After the other mods, so their changes to blocks are included.</summary>
    public override double ExecuteOrder() => 0.99;

    /// <summary>The server lets go of the blocks' textures once it has started, so hold on to them here.</summary>
    public override void AssetsFinalize(ICoreAPI api)
    {
        foreach (var block in api.World.Blocks)
            if (block?.Textures != null) textures[block] = block.Textures;
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        this.api = api;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => Later(500, () =>
        {
            job = RenderJob.Load(JobFile!);
            foreach (var (block, own) in textures) block.Textures ??= own;

            var spawn = api.World.DefaultSpawnPosition.AsBlockPos;
            int x = spawn.X + job.Center[0], z = spawn.Z + job.Center[1], reach = job.Radius + ChunkSize;
            api.WorldManager.LoadChunkColumnPriority((x - reach) / ChunkSize, (z - reach) / ChunkSize, (x + reach) / ChunkSize, (z + reach) / ChunkSize,
                new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => Later(500, () => Build(x, z)) });
        }));
    }

    /// <summary>Runs a step after a delay; a step that fails ends the server, so render.sh never hangs.</summary>
    private void Later(int milliseconds, Action step) => api.Event.RegisterCallback(_ =>
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            api.Logger.Error(LogPrefix + "failed: " + e);
            api.Server.ShutDown();
        }
    }, milliseconds);

    private int GroundAt(int x, int z) => api.World.BlockAccessor.GetTerrainMapheightAt(new BlockPos(x, 0, z)) + 1;

    private void Build(int x, int z)
    {
        var center = new BlockPos(x, GroundAt(x, z), z);
        if (job.ClearRadius > 0) Clear(center);
        foreach (var placement in job.Place) Put(placement, center);
        api.World.Calendar.Add(job.Days * api.World.Calendar.HoursPerDay);
        // Lets the light update around the new blocks
        Later(500, () => Render(center));
    }

    private void Clear(BlockPos center)
    {
        var accessor = api.World.BlockAccessor;
        var radius = job.ClearRadius;
        for (var x = center.X - radius; x <= center.X + radius; x++)
            for (var z = center.Z - radius; z <= center.Z + radius; z++)
                for (var y = GroundAt(x, z); y < Math.Min(center.Y + 40, accessor.MapSizeY); y++)
                {
                    var pos = new BlockPos(x, y, z);
                    if (accessor.GetBlock(pos).BlockMaterial is EnumBlockMaterial.Plant or EnumBlockMaterial.Leaves or EnumBlockMaterial.Wood)
                        accessor.SetBlock(0, pos);
                }
    }

    private void Put(Placement placement, BlockPos center)
    {
        var block = api.World.GetBlock(new AssetLocation(placement.Block)) ?? throw new Exception($"No block {placement.Block}; is its mod loaded?");
        int x = center.X + placement.At[0], z = center.Z + placement.At[^1];
        var pos = new BlockPos(x, GroundAt(x, z) + (placement.At.Length == 3 ? placement.At[1] : 0), z);
        api.World.BlockAccessor.SetBlock(block.Id, pos);
        if (placement.BlockEntity == null) return;

        var entity = api.World.BlockAccessor.GetBlockEntity(pos) ?? throw new Exception($"{placement.Block} has no block entity to set");
        var saved = new TreeAttribute();
        entity.ToTreeAttributes(saved);
        saved.MergeTree((TreeAttribute)JsonAttributes.From(placement.BlockEntity, api.World));
        entity.FromTreeAttributes(saved, api.World);
    }

    private void Render(BlockPos center)
    {
        var watch = Stopwatch.StartNew();
        var scene = new Scene(api, center, job.Radius);
        Log($"meshed {scene.VertexCount} vertices in {watch.ElapsedMilliseconds} ms");
        Report("textures not found", scene.Atlas.Missing);
        Report("shapes not drawn", scene.Tesselator.Failures);
        Report("block entities that could not draw themselves", scene.Client.Failures);
        Report("client API used but not covered", scene.Client.Uncovered);

        var renderer = new SceneRenderer(api, scene, job.Width, job.Height);
        foreach (var shot in job.Shots)
        {
            watch.Restart();
            var file = Path.Combine(OutputDir, shot.Output);
            renderer.Render(shot, file);
            Log($"wrote {file} in {watch.ElapsedMilliseconds} ms");
        }

        Log("done");
        api.Server.ShutDown();
    }

    private void Report(string what, ICollection<string> items)
    {
        if (items.Count == 0) return;
        const int shown = 15;
        Log($"{what} ({items.Count}):\n  " + string.Join("\n  ", items.Take(shown)) + (items.Count > shown ? "\n  ..." : ""));
    }

    private void Log(string message) => api.Logger.Notification(LogPrefix + message);
}
