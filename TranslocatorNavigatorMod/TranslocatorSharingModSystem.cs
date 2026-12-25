using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// Lets two players exchange the translocators they know, once one asked and the other accepted. Clients can't reach each other
/// directly, so this is the one part of the mod that also runs on the server; without the mod there, everything else works as
/// usual.
/// </summary>
public class TranslocatorSharingModSystem : ModSystem
{
    public const string ChannelName = "nf3ttranslocatornavigator";

    private ShareClient? client;
    private ShareServer? server;

    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<ShareRequestPacket>()
            .RegisterMessageType<ShareAnswerPacket>()
            .RegisterMessageType<ShareStatusPacket>()
            .RegisterMessageType<ShareListPacket>();
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = new ShareServer(api, api.Network.GetChannel(ChannelName));
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        var navigator = api.ModLoader.GetModSystem<TranslocatorNavigatorModSystem>();
        client = new ShareClient(api, api.Network.GetChannel(ChannelName), () => navigator.Context);
    }
}
