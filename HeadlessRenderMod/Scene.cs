using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// The world around a point as one mesh, in the vertex format of the game's chunk shaders. Cubes, soil, crossed planes and
/// water are meshed here (the engine's chunk tesselator needs a running client); everything with a shape goes through
/// <see cref="EngineTesselator"/>, and block entities draw themselves through <see cref="ClientStandIn"/>.
/// </summary>
public sealed class Scene
{
    public const int FloatsPerVertex = 9, IntsPerVertex = 2;

    /// <summary>x, y, z (from <see cref="Center"/>), u, v, block light r, g, b, sun light.</summary>
    public readonly List<float> Floats = [];
    /// <summary>Render flags, color map data.</summary>
    public readonly List<int> Ints = [];
    public readonly List<uint> Solid = [], Liquid = [];

    public readonly BlockPos Center;
    public readonly int Radius;
    public readonly BlockAtlas Atlas;
    public readonly ColorMaps ColorMaps;
    public readonly EngineTesselator Tesselator;
    public readonly ClientStandIn Client;

    private readonly ICoreServerAPI api;
    private readonly IBlockAccessor accessor;
    private readonly Block[,,] blocks, fluids;
    private readonly Vec4f[,,] light;
    private readonly int minY, width, height;
    private readonly int temperature, rain;

    // North, east, south, west, up, down, as BlockFacing.ALLFACES: the direction, then the face's four corners seen from
    // outside (top left, top right, bottom right, bottom left).
    private static readonly int[][] Directions = [[0, 0, -1], [1, 0, 0], [0, 0, 1], [-1, 0, 0], [0, 1, 0], [0, -1, 0]];
    private static readonly int[][] Corners =
    [
        [1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0],
        [1, 1, 1, 1, 1, 0, 1, 0, 0, 1, 0, 1],
        [0, 1, 1, 1, 1, 1, 1, 0, 1, 0, 0, 1],
        [0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0],
        [0, 1, 0, 1, 1, 0, 1, 1, 1, 0, 1, 1],
        [0, 0, 1, 1, 0, 1, 1, 0, 0, 0, 0, 0],
    ];
    private const int Up = 4, Down = 5;

    public Scene(ICoreServerAPI api, BlockPos center, int radius)
    {
        (this.api, Center, Radius) = (api, center, radius);
        accessor = api.World.BlockAccessor;
        Atlas = new BlockAtlas(api);
        ColorMaps = new ColorMaps(Atlas);
        Tesselator = new EngineTesselator(api, Atlas, ColorMaps);
        Client = new ClientStandIn(api, Tesselator);

        var climate = accessor.GetClimateAt(center, EnumGetClimateMode.WorldGenValues);
        temperature = Math.Clamp(Climate.DescaleTemperature(climate.Temperature), 0, 255);
        rain = (int)(climate.Rainfall * 255);

        int lowest = int.MaxValue, highest = 0;
        for (var x = -radius; x <= radius; x += 4)
            for (var z = -radius; z <= radius; z += 4)
            {
                lowest = Math.Min(lowest, accessor.GetTerrainMapheightAt(new BlockPos(center.X + x, 0, center.Z + z)));
                highest = Math.Max(highest, accessor.GetRainMapHeightAt(center.X + x, center.Z + z));
            }

        minY = Math.Max(1, lowest - 6);
        width = 2 * radius + 1;
        height = Math.Min(api.WorldManager.MapSizeY - 2, highest + 14) - minY + 1;
        blocks = new Block[width, height, width];
        fluids = new Block[width, height, width];
        light = new Vec4f[width, height, width];
        Read();

        for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
                for (var z = 0; z < width; z++)
                {
                    AddLiquid(x, y, z);
                    AddBlock(x, y, z);
                }
    }

    private void Read()
    {
        var pos = new BlockPos(0);
        for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
                for (var z = 0; z < width; z++)
                {
                    pos.Set(Center.X - Radius + x, minY + y, Center.Z - Radius + z);
                    blocks[x, y, z] = accessor.GetBlock(pos, BlockLayersAccess.Solid);
                    fluids[x, y, z] = accessor.GetBlock(pos, BlockLayersAccess.Fluid);
                    // Only the client has the tables that turn levels into colors, so this is an approximation.
                    var sun = MathF.Pow(Math.Min(1, accessor.GetLightLevel(pos, EnumLightLevelType.OnlySunLight) / (float)api.World.SunBrightness), 1.4f);
                    var lamp = accessor.GetLightLevel(pos, EnumLightLevelType.OnlyBlockLight) / 31f;
                    lamp *= lamp;
                    light[x, y, z] = new Vec4f(lamp, lamp * 0.82f, lamp * 0.6f, sun);
                }
    }

    private Block? At(int x, int y, int z) =>
        x < 0 || y < 0 || z < 0 || x >= width || y >= height || z >= width ? null : blocks[x, y, z];

    /// <summary>Whether the neighbour on a side covers that side. Outside the scene counts as covered, except above.</summary>
    private bool IsCovered(int x, int y, int z, int face)
    {
        var d = Directions[face];
        var neighbour = At(x + d[0], y + d[1], z + d[2]);
        return neighbour == null ? face != Up : neighbour.SideOpaque[BlockFacing.ALLFACES[face].Opposite.Index];
    }

    private void AddBlock(int x, int y, int z)
    {
        var block = blocks[x, y, z];
        if (block.Id == 0 || block.RenderPass == EnumChunkRenderPass.Meta || block.DrawType is EnumDrawType.Empty or EnumDrawType.Liquid) return;

        // Layers are 1 to 7 eighths of a block high
        if (block.DrawType is EnumDrawType.Cube or EnumDrawType.TopSoil or >= EnumDrawType.BlockLayer_1 and <= EnumDrawType.BlockLayer_7)
        {
            AddCube(x, y, z, block, block.DrawType <= EnumDrawType.BlockLayer_7 ? (int)block.DrawType / 8f : 1);
            return;
        }

        if (Enumerable.Range(0, 6).All(face => IsCovered(x, y, z, face))) return;

        var brightness = light[x, y, z];
        if (brightness.A < 0.05f && y + 1 < height) brightness = light[x, y + 1, z];

        float offsetX = 0, offsetZ = 0;
        if (block.RandomDrawOffset != 0)
        {
            var random = GameMath.MurmurHash3Mod(Center.X - Radius + x, 0, Center.Z - Radius + z, 1024);
            offsetX = (random % 32 - 16) / 64f / block.RandomDrawOffset;
            offsetZ = (random / 32 - 16) / 64f / block.RandomDrawOffset;
        }

        var at = new Vec3f(x - Radius + offsetX, y + minY - Center.Y, z - Radius + offsetZ);
        if (block.DrawType is EnumDrawType.Cross or EnumDrawType.CrossAndSnowlayer)
        {
            AddCross(at, block, brightness);
            return;
        }

        if (block.EntityClass != null && accessor.GetBlockEntity(new BlockPos(Center.X - Radius + x, minY + y, Center.Z - Radius + z)) is { } entity)
        {
            var (meshes, replacesBlock) = Client.Draw(entity);
            foreach (var own in meshes) AddMesh(at, block, own, brightness);
            if (replacesBlock) return;
        }

        if (Tesselator.BlockMesh(block) is { } mesh) AddMesh(at, block, mesh, brightness);
    }

    private void AddCube(int x, int y, int z, Block block, float top)
    {
        for (var face = 0; face < 6; face++)
        {
            if ((top == 1 || face != Up) && IsCovered(x, y, z, face)) continue;

            var texture = Atlas.Get(TextureOf(block, face));
            AddFace(x, y, z, face, top, block, texture.x1, texture.x2, texture, tinted: block.DrawType != EnumDrawType.TopSoil);

            // Soil has its grass as a second texture: the left half is for the sides, the right half for the top.
            if (block.DrawType != EnumDrawType.TopSoil || face == Down || !block.Textures.TryGetValue("specialSecondTexture", out var second)) continue;
            var grass = Atlas.Get(second);
            var middle = (grass.x1 + grass.x2) / 2;
            AddFace(x, y, z, face, top, block, face == Up ? middle : grass.x1, face == Up ? grass.x2 : middle, grass, tinted: true);
        }
    }

    private void AddFace(int x, int y, int z, int face, float top, Block block, float u1, float u2, TextureAtlasPosition texture, bool tinted)
    {
        var (d, c) = (Directions[face], Corners[face]);
        var flags = VertexFlags.PackNormal(new Vec3f(d[0], d[1], d[2])) | block.VertexFlags.GlowLevel;
        var tint = TintOf(block, tinted);
        for (var i = 0; i < 4; i++)
            AddVertex(x - Radius + c[i * 3], y + minY - Center.Y + c[i * 3 + 1] * top, z - Radius + c[i * 3 + 2],
                i is 0 or 3 ? u1 : u2, i < 2 ? texture.y1 : texture.y2, SmoothLight(x, y, z, d, c, i), flags, tint);
        AddQuad(Solid);
    }

    /// <summary>The average light of the four cells that touch a corner on the outside of a face; solid ones darken it.</summary>
    private Vec4f SmoothLight(int x, int y, int z, int[] d, int[] corners, int corner)
    {
        var sum = new Vec4f();
        // The two axes that lie in the face
        int first = d[0] != 0 ? 1 : 0, second = d[2] != 0 ? 1 : 2;
        for (var i = 0; i < 4; i++)
        {
            int[] cell = [x + d[0], y + d[1], z + d[2]];
            cell[first] += (i & 1) * (corners[corner * 3 + first] * 2 - 1);
            cell[second] += (i >> 1) * (corners[corner * 3 + second] * 2 - 1);
            if (At(cell[0], cell[1], cell[2]) is not { } block)
            {
                sum.A += 0.25f;
                continue;
            }

            if (block.SideOpaque[0] && block.SideOpaque[1] && block.SideOpaque[Up] && block.SideOpaque[Down])
            {
                sum.A += 0.03f;
                continue;
            }

            var l = light[cell[0], cell[1], cell[2]];
            sum = new Vec4f(sum.R + l.R / 4, sum.G + l.G / 4, sum.B + l.B / 4, sum.A + l.A / 4);
        }

        return sum;
    }

    private void AddCross(Vec3f at, Block block, Vec4f brightness)
    {
        const float a = 0.15f, b = 1 - a;
        var texture = Atlas.Get(TextureOf(block, 0));
        var flags = VertexFlags.PackNormal(new Vec3f(0, 1, 0));
        var tint = TintOf(block, true);
        foreach (var (x1, z1, x2, z2) in new[] { (a, a, b, b), (b, a, a, b) })
        {
            AddVertex(at.X + x1, at.Y + 1, at.Z + z1, texture.x1, texture.y1, brightness, flags, tint);
            AddVertex(at.X + x2, at.Y + 1, at.Z + z2, texture.x2, texture.y1, brightness, flags, tint);
            AddVertex(at.X + x2, at.Y, at.Z + z2, texture.x2, texture.y2, brightness, flags, tint);
            AddVertex(at.X + x1, at.Y, at.Z + z1, texture.x1, texture.y2, brightness, flags, tint);
            AddQuad(Solid);
        }
    }

    /// <summary>Only the surface, as a flat plane. The game's water shader isn't used.</summary>
    private void AddLiquid(int x, int y, int z)
    {
        var fluid = fluids[x, y, z];
        if (fluid.DrawType != EnumDrawType.Liquid || y + 1 >= height || fluids[x, y + 1, z].Id != 0 || IsCovered(x, y, z, Up)) return;

        const float level = 0.9f, tile = 32f / BlockAtlas.Size;
        var texture = Atlas.Get(TextureOf(fluid, Up));
        float u2 = Math.Min(texture.x2, texture.x1 + tile), v2 = Math.Min(texture.y2, texture.y1 + tile);
        float left = x - Radius, top = y + minY - Center.Y + level, front = z - Radius;
        var flags = VertexFlags.PackNormal(new Vec3f(0, 1, 0));
        var tint = TintOf(fluid, true);
        var brightness = light[x, y + 1, z];
        AddVertex(left, top, front, texture.x1, texture.y1, brightness, flags, tint);
        AddVertex(left + 1, top, front, u2, texture.y1, brightness, flags, tint);
        AddVertex(left + 1, top, front + 1, u2, v2, brightness, flags, tint);
        AddVertex(left, top, front + 1, texture.x1, v2, brightness, flags, tint);
        AddQuad(Liquid);
    }

    private void AddMesh(Vec3f at, Block block, MeshData mesh, Vec4f brightness)
    {
        var first = (uint)VertexCount;
        var untinted = TintOf(block, false);
        for (var i = 0; i < mesh.VerticesCount; i++)
        {
            var tint = untinted;
            if (mesh.SeasonColorMapIds != null && i / 4 < mesh.SeasonColorMapIds.Length) tint |= mesh.SeasonColorMapIds[i / 4];
            if (mesh.ClimateColorMapIds != null && i / 4 < mesh.ClimateColorMapIds.Length) tint |= mesh.ClimateColorMapIds[i / 4] << 8;
            AddVertex(at.X + mesh.xyz[i * 3], at.Y + mesh.xyz[i * 3 + 1], at.Z + mesh.xyz[i * 3 + 2], mesh.Uv[i * 2], mesh.Uv[i * 2 + 1],
                brightness, mesh.Flags[i] | block.VertexFlags.All, tint);
        }

        for (var i = 0; i < mesh.IndicesCount; i++) Solid.Add(first + (uint)mesh.Indices[i]);
    }

    private static CompositeTexture TextureOf(Block block, int face)
    {
        var textures = block.Textures;
        if (textures == null || textures.Count == 0) return new CompositeTexture(new AssetLocation("unknown"));
        return textures.TryGetValue(BlockFacing.ALLFACES[face].Code, out var texture)
               || textures.TryGetValue(face is Up or Down ? "verticals" : "horizontals", out texture)
               || textures.TryGetValue("all", out texture)
            ? texture
            : textures.Values.First();
    }

    /// <summary>The bits <c>calcColorMapUvs</c> in the game's <c>colormap.vsh</c> reads.</summary>
    private int TintOf(Block block, bool tinted) =>
        (tinted ? ColorMaps.IdOf(block.SeasonColorMap) | ColorMaps.IdOf(block.ClimateColorMap) << 8 : 0)
        | (block.Frostable ? 1 << 12 : 0) | temperature << 16 | rain << 24;

    public int VertexCount => Floats.Count / FloatsPerVertex;

    private void AddVertex(float x, float y, float z, float u, float v, Vec4f brightness, int flags, int tint)
    {
        Floats.AddRange([x, y, z, u, v, brightness.R, brightness.G, brightness.B, brightness.A]);
        Ints.AddRange([flags, tint]);
    }

    private void AddQuad(List<uint> indices)
    {
        var first = (uint)VertexCount - 4;
        indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }
}
