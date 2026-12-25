using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorSharing;

/// <summary>
/// The server half of sharing translocators; the client half is part of Translocator Navigator. It is a mod of its own, with
/// side "Server", on purpose: if the Navigator itself were "Universal", a client would disable its Navigator (and Translocator
/// Locator with it) on every server that has another version of it. Clients are not told about server-only mods.
/// </summary>
public class TranslocatorSharingModSystem : ModSystem
{
    private ShareServer? server;

    public override bool ShouldLoad(EnumAppSide side)
    {
        return side == EnumAppSide.Server;
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        var channel = api.Network.RegisterChannel(ShareChannel.Name);
        ShareChannel.RegisterMessages(channel);
        server = new ShareServer(api, channel);
    }
}
