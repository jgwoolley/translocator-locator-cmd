using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.MapSharing;

/// <summary>
/// The server half of what players share with each other: places on the map (<see cref="LocationServer"/>) and known
/// translocators (<see cref="ShareServer"/>). The client half is part of Translocator Navigator.
/// <para>
/// The mod ID is still "nf3tcentermap", from when this was a client mod that centered the map. It is a server-only mod on
/// purpose: a "Universal" one gets disabled on clients that have another version of it, see NEW_MODS.md.
/// </para>
/// </summary>
public class MapSharingModSystem : ModSystem
{
    private ShareServer? translocators;
    private LocationServer? locations;

    public override bool ShouldLoad(EnumAppSide side)
    {
        return side == EnumAppSide.Server;
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        var channel = api.Network.RegisterChannel(ShareChannel.Name);
        ShareChannel.RegisterMessages(channel);
        var players = new SharingPlayers(api, channel);
        translocators = new ShareServer(api, channel, players);
        locations = new LocationServer(api, channel, players);
    }
}
