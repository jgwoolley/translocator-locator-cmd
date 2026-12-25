using SkiaSharp;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace Nf3t.VintageStory.HeadlessRender;

/// <summary>
/// One big texture holding every texture the scene uses, filled as they are asked for. The files are read from the asset
/// folders directly, since a server doesn't load textures.
/// </summary>
public sealed class BlockAtlas
{
    public const int Size = 4096;
    /// <summary>Each texture's edge is repeated around it, so neighbours don't bleed in.</summary>
    private const int Border = 2;

    public readonly SKBitmap Bitmap = new(Size, Size, SKColorType.Rgba8888, SKAlphaType.Unpremul);
    public readonly SortedSet<string> Missing = [];

    private readonly List<(string Domain, string Dir)> roots = [];
    private readonly Dictionary<string, TextureAtlasPosition> positions = [];
    private int nextX, nextY, rowHeight;

    public BlockAtlas(ICoreAPI api)
    {
        Bitmap.Erase(SKColors.Transparent);
        foreach (var dir in new[] { "survival", "game", "creative" }) roots.Add(("game", Path.Combine(GamePaths.AssetsPath, dir)));
        // Mod folders and the unpacked copies of mod zips
        foreach (var origin in api.Assets.Origins.Select(o => o.OriginPath).Concat(api.ModLoader.Mods.Select(m => Path.Combine(m.SourcePath, "assets"))).Distinct())
            if (Directory.Exists(origin))
                foreach (var dir in Directory.GetDirectories(origin)) roots.Add((Path.GetFileName(dir), dir));
    }

    public SKBitmap? Load(AssetLocation location)
    {
        var path = location.Path;
        if (path.StartsWith("textures/")) path = path["textures/".Length..];
        if (path.EndsWith(".png")) path = path[..^".png".Length];
        foreach (var (domain, dir) in roots)
        {
            var file = Path.Combine(dir, "textures", path + ".png");
            if (domain != location.Domain || !File.Exists(file)) continue;
            var bounds = SKBitmap.DecodeBounds(file);
            return SKBitmap.Decode(file, new SKImageInfo(bounds.Width, bounds.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        }

        return null;
    }

    /// <summary>The first file a "name*" location matches; other locations are returned as they are.</summary>
    public AssetLocation FirstMatch(AssetLocation location, string category, string extension)
    {
        if (!location.Path.EndsWith('*')) return location;
        foreach (var (domain, dir) in roots)
        {
            if (domain != location.Domain) continue;
            var root = Path.Combine(dir, category);
            var prefix = Path.Combine(root, location.Path.TrimEnd('*'));
            var folder = Path.GetDirectoryName(prefix)!;
            if (!Directory.Exists(folder)) continue;
            var file = Directory.GetFiles(folder, Path.GetFileName(prefix) + "*" + extension).Order(StringComparer.Ordinal).FirstOrDefault();
            if (file != null) return new AssetLocation(domain, Path.GetRelativePath(root, file)[..^extension.Length]);
        }

        return location;
    }

    public TextureAtlasPosition Unknown => Get(new CompositeTexture(new AssetLocation("unknown")));

    public TextureAtlasPosition Get(CompositeTexture texture)
    {
        var location = FirstMatch(texture.Base, "textures", ".png");
        var overlays = texture.BlendedOverlays ?? [];
        var key = location + string.Concat(overlays.Select(o => "++" + o.Base));
        if (positions.TryGetValue(key, out var known)) return known;

        var bitmap = Load(location);
        if (bitmap == null)
        {
            Missing.Add(key);
            return positions[key] = Unknown;
        }

        using var canvas = new SKCanvas(bitmap);
        foreach (var overlay in overlays)
            if (Load(overlay.Base) is { } image) canvas.DrawBitmap(image, new SKRect(0, 0, bitmap.Width, bitmap.Height));
        canvas.Flush();
        return positions[key] = Insert(bitmap);
    }

    private TextureAtlasPosition Insert(SKBitmap bitmap)
    {
        int width = bitmap.Width, height = bitmap.Height;
        if (nextX + width + 2 * Border > Size)
        {
            nextX = 0;
            nextY += rowHeight;
            rowHeight = 0;
        }

        if (nextY + height + 2 * Border > Size) throw new Exception("The scene uses more textures than fit in the atlas; use a smaller radius");

        for (var y = -Border; y < height + Border; y++)
            for (var x = -Border; x < width + Border; x++)
                Bitmap.SetPixel(nextX + Border + x, nextY + Border + y, bitmap.GetPixel(Math.Clamp(x, 0, width - 1), Math.Clamp(y, 0, height - 1)));

        var position = new TextureAtlasPosition
        {
            x1 = (nextX + Border) / (float)Size,
            y1 = (nextY + Border) / (float)Size,
            x2 = (nextX + Border + width) / (float)Size,
            y2 = (nextY + Border + height) / (float)Size,
        };
        nextX += width + 2 * Border;
        rowHeight = Math.Max(rowHeight, height + 2 * Border);
        return position;
    }
}
