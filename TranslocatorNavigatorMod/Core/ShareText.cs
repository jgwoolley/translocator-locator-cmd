namespace Nf3t.VintageStory.Common;

/// <summary>Text from other players, made safe for chat, and chat links to places.</summary>
public static class ShareText
{
    public const int MaxNameLength = 48;

    /// <summary>Removes characters that could be read as chat markup (or as part of a link), and bounds the length.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var cleaned = new string(text.Where(c => !char.IsControl(c) && c is not ('<' or '>' or '&' or '"')).ToArray()).Trim();
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength].Trim() : cleaned;
    }

    /// <summary>A place as shown to players: relative to spawn, like the map, e.g. "[120, 72, -45] Old mine".</summary>
    public static string Describe(SimplePos pos, string? name, SimplePos spawn)
    {
        var label = Clean(name);
        return $"[{pos.ToRelativeString(spawn)}]" + (label == "" ? "" : " " + label);
    }

    /// <summary>Link target "x,y,z[,name]" with absolute coordinates.</summary>
    public static string PlaceLink(string protocol, SimplePos pos, string? name)
    {
        var label = Clean(name);
        return $"{protocol}://{pos.X},{pos.Y},{pos.Z}" + (label == "" ? "" : "," + Uri.EscapeDataString(label));
    }

    /// <summary>Reads what <see cref="PlaceLink"/> wrote.</summary>
    public static bool TryParsePlaceLink(string href, string protocol, out SimplePos pos, out string name)
    {
        pos = default;
        name = "";
        if (!href.StartsWith(protocol + "://", StringComparison.Ordinal)) return false;
        var parts = href[(protocol.Length + 3)..].Split(',', 4);
        if (parts.Length < 3 || !int.TryParse(parts[0], out var x) || !int.TryParse(parts[1], out var y) ||
            !int.TryParse(parts[2], out var z))
            return false;
        pos = new SimplePos(x, y, z);
        if (parts.Length == 4) name = Clean(Uri.UnescapeDataString(parts[3]));
        return true;
    }

    /// <summary>The chat message for players without Translocator Navigator. The game's own <c>worldmap://=x=y=z=name</c> links
    /// open the map there and add a waypoint with that name, so it must not be empty.</summary>
    public static string WorldMapMessage(string playerName, SimplePos pos, string? name, SimplePos spawn)
    {
        var player = Clean(playerName);
        var label = Clean(name).Replace("=", " ").Trim();
        if (label == "") label = $"Shown by {player}";
        return $"<strong>{player}</strong> wants to show you a location: {Describe(pos, name, spawn)}. " +
               $"<a href=\"worldmap://={pos.X}={pos.Y}={pos.Z}={label}\">Show on map</a> (adds a waypoint)";
    }
}
