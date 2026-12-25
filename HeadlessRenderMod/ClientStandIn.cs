using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// Lets block entities draw themselves on a server. Their <c>OnTesselation</c> is client code, so for the length of that call
/// their <c>Api</c> is replaced by a stand-in for the client API: the parts drawing needs, and the server's own world,
/// assets and logger for the rest.
/// </summary>
public sealed class ClientStandIn
{
    /// <summary>Client API members that were used but aren't covered: what to add when something doesn't draw right.</summary>
    public readonly SortedSet<string> Uncovered = [];
    public readonly SortedSet<string> Failures = [];

    private readonly ICoreClientAPI capi;
    private readonly ITesselatorAPI tesselator;

    public ClientStandIn(ICoreAPI api, EngineTesselator engine)
    {
        void Report(string member) => Uncovered.Add(member);
        var atlas = engine.Atlas;
        ICoreClientAPI client = null!;

        tesselator = StandIn.For<ITesselatorAPI>(null, new()
        {
            [nameof(ITesselatorAPI.TesselateShape)] = args =>
            {
                TesselateShape(engine, args);
                return null;
            },
            [nameof(ITesselatorAPI.TesselateBlock)] = args =>
            {
                args[1] = engine.BlockMesh((Block)args[0]!)?.Clone() ?? new MeshData(4, 6);
                return null;
            },
            [nameof(ITesselatorAPI.GetTextureSource)] = args => args[0] is Block block ? engine.TextureSource(block) : throw Unsupported("textures of items and entities"),
            [nameof(ITesselatorAPI.GetTexSource)] = args => args[0] is Block block ? engine.TextureSource(block) : throw Unsupported("textures of items and entities"),
        }, Report);

        var manager = StandIn.For<ITesselatorManager>(null, new()
        {
            [nameof(ITesselatorManager.GetDefaultBlockMesh)] = args => engine.BlockMesh((Block)args[0]!) ?? new MeshData(4, 6),
            [nameof(ITesselatorManager.GetCachedShape)] = args => Shape.TryGet(api, ((AssetLocation)args[0]!).Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json")),
            [nameof(ITesselatorManager.CreateMesh)] = args =>
            {
                var composite = (CompositeShape)args[1]!;
                return engine.Mesh((string)args[0]!, composite, shape => args[3] as ITexPositionSource ?? ((TextureSourceBuilder)args[2]!)(shape, composite.Base.ToShortString()));
            },
        }, Report);

        var textures = StandIn.For<IBlockTextureAtlasAPI>(null, new()
        {
            ["get_Size"] = _ => new Size2i(BlockAtlas.Size, BlockAtlas.Size),
            ["get_SubPixelPaddingX"] = _ => 0f,
            ["get_SubPixelPaddingY"] = _ => 0f,
            ["get_UnknownTexturePosition"] = _ => atlas.Unknown,
            ["get_Item"] = args => atlas.Get(new CompositeTexture((AssetLocation)args[0]!)),
            [nameof(IBlockTextureAtlasAPI.GetPosition)] = args => engine.TextureSource((Block)args[0]!)[(string)args[1]!],
            [nameof(ITextureAtlasAPI.GetOrInsertTexture)] = args =>
            {
                args[1] = 0;
                args[2] = atlas.Get(args[0] as CompositeTexture ?? new CompositeTexture((AssetLocation)args[0]!));
                return true;
            },
        }, Report);

        var world = StandIn.For<IClientWorldAccessor>(api.World, new()
        {
            ["get_Side"] = _ => EnumAppSide.Client,
            ["get_Api"] = _ => client,
        }, Report);

        // A cache of its own: mods use the same keys on both sides for different things.
        var cache = new Dictionary<string, object>();
        client = capi = StandIn.For<ICoreClientAPI>(api, new()
        {
            ["get_Side"] = _ => EnumAppSide.Client,
            ["get_World"] = _ => world,
            ["get_ObjectCache"] = _ => cache,
            ["get_Tesselator"] = _ => tesselator,
            ["get_TesselatorManager"] = _ => manager,
            ["get_BlockTextureAtlas"] = _ => textures,
        }, Report);
    }

    /// <summary>What the block entity draws. <c>ReplacesBlock</c> is whether the block's own shape is left out.</summary>
    public (List<MeshData> Meshes, bool ReplacesBlock) Draw(BlockEntity entity)
    {
        if (TryDraw(entity) is { } drawn) return drawn;

        // One behavior that needs a real client (doors, support beams) shouldn't take the rest of the block with it
        var behaviors = entity.Behaviors;
        try
        {
            entity.Behaviors = [];
            return behaviors.Count > 0 && TryDraw(entity) is { } rest ? rest : ([], false);
        }
        finally
        {
            entity.Behaviors = behaviors;
        }
    }

    private (List<MeshData>, bool)? TryDraw(BlockEntity entity)
    {
        var pool = new MeshCollector();
        var api = entity.Api;
        var behaviorApis = entity.Behaviors.Select(b => b.Api).ToArray();
        try
        {
            entity.Api = capi;
            foreach (var behavior in entity.Behaviors) behavior.Api = capi;
            return (pool.Meshes, entity.OnTesselation(pool, tesselator));
        }
        catch (Exception e)
        {
            var where = new System.Diagnostics.StackTrace(e).GetFrame(0)?.GetMethod();
            Failures.Add($"{entity.Block?.Code}{(entity.Behaviors.Count > 0 ? " (with its behaviors)" : "")}: {e.GetType().Name} in {where?.DeclaringType?.Name}.{where?.Name}");
            return null;
        }
        finally
        {
            entity.Api = api;
            for (var i = 0; i < behaviorApis.Length; i++) entity.Behaviors[i].Api = behaviorApis[i];
        }
    }

    /// <summary>All the overloads, as calls to the one the engine tesselator has.</summary>
    private static void TesselateShape(EngineTesselator engine, object?[] args)
    {
        switch (args)
        {
            case [TesselationMetaData meta, Shape shape, _]:
                engine.Tesselate(meta, shape, out var mesh);
                args[2] = mesh;
                break;
            case [CollectibleObject collectible, Shape shape, _, var rotation, var quantity, var selective]:
                if (collectible is not Block block) throw Unsupported("item shapes");
                engine.Tesselate(new TesselationMetaData
                {
                    TypeForLogging = block.Code.ToString(),
                    TexSource = engine.TextureSource(block, shape),
                    Rotation = rotation as Vec3f,
                    QuantityElements = (int?)quantity,
                    SelectiveElements = selective as string[],
                }, shape, out mesh);
                args[2] = mesh;
                break;
            case [string type, Shape shape, _, ITexPositionSource textures, var rotation, int glow, byte climate, byte season, var quantity, var selective]:
                engine.Tesselate(new TesselationMetaData
                {
                    TypeForLogging = type,
                    TexSource = textures,
                    Rotation = rotation as Vec3f,
                    GeneralGlowLevel = glow,
                    ClimateColorMapId = climate,
                    SeasonColorMapId = season,
                    QuantityElements = (int?)quantity,
                    SelectiveElements = selective as string[],
                }, shape, out mesh);
                args[2] = mesh;
                break;
            default: throw Unsupported("this TesselateShape overload");
        }
    }

    private static NotSupportedException Unsupported(string what) => new("The client stand-in doesn't support " + what);

    private sealed class MeshCollector : ITerrainMeshPool
    {
        public readonly List<MeshData> Meshes = [];

        public void AddMeshData(MeshData data, int lodLevel = 1)
        {
            if (data != null) Meshes.Add(data);
        }

        public void AddMeshData(MeshData data, float[] tfMatrix, int lodLevel = 1)
        {
            if (data != null) Meshes.Add(data.Clone().MatrixTransform(tfMatrix));
        }

        public void AddMeshData(MeshData data, ColorMapData colorMapData, int lodLevel = 1) => AddMeshData(data, lodLevel);
    }
}
