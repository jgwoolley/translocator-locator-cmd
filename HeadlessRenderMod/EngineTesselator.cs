using System.Runtime.CompilerServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// Turns shapes into meshes with the engine's own <see cref="ShapeTesselator"/>, which works without a running client as long
/// as nothing asks it for the client's atlases or color maps. This class takes care of both.
/// </summary>
public sealed class EngineTesselator(ICoreAPI api, BlockAtlas atlas, ColorMaps colorMaps)
{
    public readonly SortedSet<string> Failures = [];
    public readonly BlockAtlas Atlas = atlas;

    private record Tint(string? Climate, string? Season);

    private readonly ShapeTesselator engine = new(null, new(), new(), new());
    private readonly Dictionary<int, MeshData?> blockMeshes = [];
    private readonly ConditionalWeakTable<Shape, Tint> tints = [];

    /// <summary>The mesh of the block's own shape, or null if it has none or it can't be made. Not to be modified.</summary>
    public MeshData? BlockMesh(Block block)
    {
        if (blockMeshes.TryGetValue(block.Id, out var known)) return known;

        MeshData? mesh = null;
        try
        {
            if (block.Shape?.Base != null) mesh = Mesh("block", block.Shape, shape => TextureSource(block, shape), block);
        }
        catch (Exception e)
        {
            Failures.Add($"{block.Code}: {e.GetType().Name} {e.Message}");
        }

        return blockMeshes[block.Id] = mesh;
    }

    public MeshData Mesh(string type, CompositeShape composite, System.Func<Shape, ITexPositionSource> textures, Block? block = null)
    {
        if (composite.BakedAlternates is { Length: > 0 } alternates) composite = alternates[0];
        var location = Atlas.FirstMatch(composite.Base, "shapes", ".json").Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json");
        var shape = (Shape.TryGet(api, location) ?? throw new Exception("no shape " + location)).Clone();
        shape.ResolveReferences(api.Logger, type);

        Tesselate(new TesselationMetaData
        {
            TypeForLogging = type,
            TexSource = textures(shape),
            Rotation = new Vec3f(composite.rotateX, composite.rotateY, composite.rotateZ),
            GeneralGlowLevel = block?.VertexFlags.GlowLevel ?? 0,
            ClimateColorMapId = colorMaps.IdOf(block?.ClimateColorMap),
            SeasonColorMapId = colorMaps.IdOf(block?.SeasonColorMap),
            QuantityElements = composite.QuantityElements,
            SelectiveElements = composite.SelectiveElements,
            IgnoreElements = composite.IgnoreElements,
        }, shape, out var mesh);

        if (composite.Scale is not (0 or 1)) mesh.Scale(new Vec3f(0.5f, 0.5f, 0.5f), composite.Scale, composite.Scale, composite.Scale);
        return mesh.Translate(composite.offsetX, composite.offsetY, composite.offsetZ);
    }

    public void Tesselate(TesselationMetaData meta, Shape shape, out MeshData mesh)
    {
        // The engine looks an element's own color map up in the client, so take those out. One tint then goes for the whole shape.
        var tint = tints.GetValue(shape, s =>
        {
            string? climate = null, season = null;
            Strip(s.Elements, ref climate, ref season);
            return new Tint(climate, season);
        });
        if (tint.Climate != null) meta.ClimateColorMapId = colorMaps.IdOf(tint.Climate);
        if (tint.Season != null) meta.SeasonColorMapId = colorMaps.IdOf(tint.Season);
        meta.UsesColorMap |= meta.ClimateColorMapId > 0 || meta.SeasonColorMapId > 0;
        meta.TexturesSizes ??= shape.TextureSizes;
        engine.TesselateShape(meta, shape, out mesh);
    }

    private void Strip(ShapeElement[]? elements, ref string? climate, ref string? season)
    {
        foreach (var element in elements ?? [])
        {
            if (colorMaps.IdOf(element.ClimateColorMap) > 0) climate ??= element.ClimateColorMap;
            if (colorMaps.IdOf(element.SeasonColorMap) > 0) season ??= element.SeasonColorMap;
            element.ClimateColorMap = element.SeasonColorMap = null;
            Strip(element.Children, ref climate, ref season);
        }
    }

    public ITexPositionSource TextureSource(Block block, Shape? shape = null) => new BlockTextures(Atlas, block, shape);

    /// <summary>A texture code is looked up in the block type, then in its "all" texture, then in the shape itself.</summary>
    private sealed class BlockTextures(BlockAtlas atlas, Block block, Shape? shape) : ITexPositionSource
    {
        public Size2i AtlasSize => new(BlockAtlas.Size, BlockAtlas.Size);

        public TextureAtlasPosition this[string code] =>
            block.Textures != null && (block.Textures.TryGetValue(code, out var texture) || block.Textures.TryGetValue("all", out texture))
                ? atlas.Get(texture)
                : shape?.Textures != null && shape.Textures.TryGetValue(code, out var location)
                    ? atlas.Get(new CompositeTexture(location))
                    : atlas.Unknown;
    }
}
