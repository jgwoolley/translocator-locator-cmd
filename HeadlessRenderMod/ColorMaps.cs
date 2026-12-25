using Newtonsoft.Json.Linq;
using OpenTK.Mathematics;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>The climate and season tints of plants and water (the game's <c>config/colormaps.json</c>), placed in the atlas.</summary>
public sealed class ColorMaps
{
    /// <summary>Where each map is in the atlas (x, y, width, height), as the shaders' <c>colorMapRects</c> wants it.</summary>
    public readonly Vector4[] Rects = new Vector4[40];

    private readonly Dictionary<string, byte> ids = [];

    public ColorMaps(BlockAtlas atlas)
    {
        foreach (var dir in new[] { "game", "survival" })
        {
            var file = Path.Combine(GamePaths.AssetsPath, dir, "config", "colormaps.json");
            if (!File.Exists(file)) continue;
            foreach (var map in JArray.Parse(File.ReadAllText(file)).ToObject<List<ColorMap>>()!)
            {
                if (ids.ContainsKey(map.Code) || ids.Count == Rects.Length || atlas.Load(map.Texture.Base) == null) continue;
                var at = atlas.Get(map.Texture);
                var padding = (float)map.Padding / BlockAtlas.Size;
                Rects[ids.Count] = new Vector4(at.x1 + padding, at.y1 + padding, at.x2 - at.x1 - 2 * padding, at.y2 - at.y1 - 2 * padding);
                ids[map.Code] = (byte)(ids.Count + 1);
            }
        }
    }

    /// <summary>The map's number in the vertex data, or 0 for none.</summary>
    public byte IdOf(string? code) => code == null ? (byte)0 : ids.GetValueOrDefault(code);
}
