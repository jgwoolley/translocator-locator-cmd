using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// Showing places on the map to other players: "Show to a player..." on the map's right-click menu (or <c>.panmapshare</c>)
/// opens <see cref="GuiDialogShareLocation"/>; the other player is asked in chat, and only their click on "Show on map" opens
/// their map there. Passed on by the Map Sharing mod on the server; without it, only <c>.panmap</c> works.
/// </summary>
public class LocationShareClient
{
    private const string LinkProtocol = "maplocation", PanProtocol = "panmap", ShareProtocol = "panmapshare";

    /// <summary>The links of this many received places keep working.</summary>
    private const int MaxReceived = 50;

    private sealed record Received(string Uid, string PlayerName, SimplePos Pos, string Name, bool Everyone);

    private readonly ICoreClientAPI capi;
    private readonly IClientNetworkChannel channel;
    private readonly Func<Context?> getContext;
    private readonly SortedDictionary<int, Received> received = new();

    // Per player who showed a place: the one they still wait for an answer to (the last one).
    private readonly Dictionary<string, int> unanswered = new();
    private int lastId;
    private GuiDialogShareLocation? dialog;

    public LocationShareClient(ICoreClientAPI capi, IClientNetworkChannel channel, Func<Context?> getContext)
    {
        this.capi = capi;
        this.channel = channel;
        this.getContext = getContext;
        channel.SetMessageHandler<LocationPacket>(OnLocation);
        channel.SetMessageHandler<LocationAnswerPacket>(OnAnswer);
        capi.Event.LevelFinalize += () =>
        {
            if (channel.Connected) channel.SendPacket(new ShareHelloPacket { Protocol = 1 });
        };
        capi.RegisterLinkProtocol(LinkProtocol, OnLink);
        capi.RegisterLinkProtocol(PanProtocol, OnPanLink);
        capi.RegisterLinkProtocol(ShareProtocol, OnShareLink);
        CreateCommands();
    }

    /// <summary>Whether the server can pass places on.</summary>
    public bool Available => channel.Connected;

    private void CreateCommands()
    {
        // Center Map 1.x, where these commands come from: a second one with the same name would fail the start of this mod.
        if (capi.ChatCommands.Get("panmap") != null || capi.ChatCommands.Get("panmapshare") != null)
        {
            capi.Logger.Warning("[Translocator Navigator] The Center Map mod is no longer needed, its commands are part of this mod. Remove it.");
            return;
        }

        var parsers = capi.ChatCommands.Parsers;
        capi.ChatCommands.Create("panmap")
            .WithDescription("Centers the open world map on coordinates and marks them, with an optional name. Does not open the map; click the link in chat for that.")
            .WithArgs(parsers.OptionalWorldPosition("coordinates"), parsers.OptionalAll("name"))
            .HandleWith(args => Pan(Context.GetSimplePos((Vec3d)args[0]), ShareText.Clean(args[1] as string)));
        capi.ChatCommands.Create("panmapshare")
            .WithDescription("Shows a location (yours without coordinates) to a player you pick, or to everyone. The server needs the Map Sharing mod.")
            .WithArgs(parsers.OptionalWorldPosition("coordinates"), parsers.OptionalAll("name"))
            .HandleWith(args =>
            {
                if (!Available) return TextCommandResult.Error(NotAvailable);
                OpenDialog(Context.GetSimplePos((Vec3d)args[0]), ShareText.Clean(args[1] as string));
                return TextCommandResult.Success();
            });
        capi.ChatCommands.Create("panmapshow")
            .WithDescription("Shows the last location another player shared with you on the map, like clicking its link in chat.")
            .HandleWith(_ =>
            {
                if (received.Count == 0) return TextCommandResult.Error("Nobody has shown you a location yet.");
                ShowReceived(received.Keys.Last());
                return TextCommandResult.Success();
            });
    }

    private const string NotAvailable = "This server does not have the Map Sharing mod, so locations can't be shared here.";

    private TextCommandResult Pan(SimplePos pos, string name)
    {
        var share = Available ? $" To show it to other players, {Link(ShareProtocol, pos, name, "click here")}." : "";
        return TextCommandResult.Success(ShowOnMap(pos, name, openIfClosed: false)
            ? $"Centered on {Describe(pos, name)}.{share}"
            : $"The world map is not open, {Link(PanProtocol, pos, name, "click here to open it there")}.{share}");
    }

    // ------------------------------------------------------------------ sending

    /// <summary>Opens the window to pick who should see this place.</summary>
    public void OpenDialog(SimplePos pos, string name)
    {
        if (!Available)
        {
            Show(NotAvailable);
            return;
        }

        dialog?.TryClose();
        dialog?.Dispose();
        dialog = new GuiDialogShareLocation(capi, Describe(pos, null), name, OtherPlayers,
            (player, chosenName) => Send(pos, chosenName, player));
        dialog.TryOpen();
    }

    private IReadOnlyList<IPlayer> OtherPlayers()
    {
        var own = capi.World.Player.PlayerUID;
        return capi.World.AllOnlinePlayers.Where(p => p.PlayerUID != own)
            .OrderBy(p => p.PlayerName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Asks <paramref name="player"/> to look at a place, or tells everyone about it if null.</summary>
    public void Send(SimplePos pos, string name, IPlayer? player)
    {
        if (!Available) return;
        channel.SendPacket(new LocationPacket
        {
            PlayerUid = player?.PlayerUID ?? "", Everyone = player == null,
            X = pos.X, Y = pos.Y, Z = pos.Z, Name = ShareText.Clean(name)
        });
        Show(player == null
            ? $"Showing {Describe(pos, name)} to everyone."
            : $"Asked {ShareText.Clean(player.PlayerName)} to look at {Describe(pos, name)}.");
    }

    private void OnAnswer(LocationAnswerPacket packet)
    {
        var name = ShareText.Clean(packet.PlayerName);
        if (name == "") name = "That player";
        Show(packet.Answer switch
        {
            LocationAnswer.Shown => $"{name} opened your location on the map.",
            LocationAnswer.Declined => $"{name} declined to see your location.",
            LocationAnswer.TooSoon => "Not sent: wait a little before showing another location" +
                                      (packet.PlayerUid == "" ? "." : $" to {name}."),
            LocationAnswer.Offline => "Not sent: that player is not online.",
            _ => $"{name} does not have Translocator Navigator and got a map link in chat instead."
        });
    }

    // ------------------------------------------------------------------ receiving

    private void OnLocation(LocationPacket packet)
    {
        var id = ++lastId;
        var location = new Received(packet.PlayerUid, ShareText.Clean(packet.PlayerName), new SimplePos(packet.X, packet.Y, packet.Z),
            ShareText.Clean(packet.Name), packet.Everyone);
        received[id] = location;
        while (received.Count > MaxReceived) received.Remove(received.Keys.First());

        var where = Describe(location.Pos, location.Name);
        if (getContext() is { } context) where += $" ({Directions.Describe(location.Pos, context.GetPlayerPos())})";
        var show = $"<a href=\"{LinkProtocol}://show/{id}\">Show on map</a>";
        if (location.Everyone)
        {
            Show($"<strong>{location.PlayerName}</strong> shows everyone a location: {where}. {show}");
            return;
        }

        unanswered[location.Uid] = id;
        Show($"<strong>{location.PlayerName}</strong> wants to show you a location: {where}. {show} or " +
             $"<a href=\"{LinkProtocol}://decline/{id}\">Decline</a>");
    }

    // Link format: maplocation://show/id or maplocation://decline/id
    private void OnLink(LinkTextComponent link)
    {
        var parts = link.Href.Replace(LinkProtocol + "://", "").Split('/', 2);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var id)) return;
        if (parts[0] == "show") ShowReceived(id);
        else if (parts[0] == "decline" && received.TryGetValue(id, out var location))
            Show(SendAnswer(id, location, LocationAnswer.Declined)
                ? $"Declined the location of {location.PlayerName}."
                : "You answered this already, or there is a newer one from that player.");
    }

    private void ShowReceived(int id)
    {
        if (!received.TryGetValue(id, out var location))
        {
            Show("This location is no longer available.");
            return;
        }

        var name = location.Name == "" ? $"Shown by {location.PlayerName}" : location.Name;
        if (ShowOnMap(location.Pos, name, openIfClosed: true)) SendAnswer(id, location, LocationAnswer.Shown);
        else Show("Could not open the world map.");
    }

    /// <summary>Answers once, and only the last place a player showed. False if there is nothing to answer.</summary>
    private bool SendAnswer(int id, Received location, LocationAnswer answer)
    {
        if (location.Everyone || !unanswered.TryGetValue(location.Uid, out var waiting) || waiting != id) return false;
        unanswered.Remove(location.Uid);
        channel.SendPacket(new LocationAnswerPacket { PlayerUid = location.Uid, Answer = answer });
        return true;
    }

    // ------------------------------------------------------------------ map

    private void OnPanLink(LinkTextComponent link)
    {
        if (!ShareText.TryParsePlaceLink(link.Href, PanProtocol, out var pos, out var name)) return;
        if (!ShowOnMap(pos, name, openIfClosed: true)) Show("Could not open the world map.");
    }

    private void OnShareLink(LinkTextComponent link)
    {
        if (ShareText.TryParsePlaceLink(link.Href, ShareProtocol, out var pos, out var name)) OpenDialog(pos, name);
    }

    /// <summary>Centers the world map on a place and marks it. The marker is gone when the map closes, and never saved. False if
    /// the map is closed and <paramref name="openIfClosed"/> is not set, or it can't be opened.</summary>
    private bool ShowOnMap(SimplePos pos, string name, bool openIfClosed)
    {
        var map = capi.ModLoader.GetModSystem<WorldMapManager>()?.worldMapDlg;
        // The minimap counts as closed: only the full map is centered.
        if (map == null || !map.IsOpened() || map.DialogType != EnumDialogType.Dialog)
        {
            if (!openIfClosed) return false;
            capi.ModLoader.GetModSystem<WorldMapManager>()?.ToggleMap(EnumDialogType.Dialog);
            map = capi.ModLoader.GetModSystem<WorldMapManager>()?.worldMapDlg;
        }

        if (map?.SingleComposer?.GetElement("mapElem") is not GuiElementMap mapElem) return false;
        mapElem.CenterMapTo(new BlockPos(pos.X, pos.Y, pos.Z));
        mapElem.mapLayers.OfType<WaypointMapLayer>().FirstOrDefault()?.AddTemporaryWaypoint(new Waypoint
        {
            Position = new Vec3d(pos.X, pos.Y, pos.Z),
            Title = name == "" ? "Marked location" : name,
            Icon = "circle",
            Color = ColorUtil.Hex2Int("#4682B4"),
            Temporary = true,
            Guid = Guid.NewGuid().ToString()
        });
        return true;
    }

    // ------------------------------------------------------------------ text

    private string Describe(SimplePos pos, string? name)
    {
        return ShareText.Describe(pos, name, getContext()?.DefaultSpawnPosition ?? default);
    }

    private static string Link(string protocol, SimplePos pos, string name, string text)
    {
        return $"<a href=\"{ShareText.PlaceLink(protocol, pos, name)}\">{text}</a>";
    }

    private void Show(string message)
    {
        capi.ShowChatMessage($"Translocator Navigator: {message}");
    }
}
