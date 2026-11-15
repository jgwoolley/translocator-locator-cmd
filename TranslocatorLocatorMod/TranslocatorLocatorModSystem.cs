using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorLocator;

public class TranslocatorLocatorModSystem : ModSystem
{
    public const string ChannelName = "nf3ttranslocatorlocator";

    /// <summary>The server half; null on the client.</summary>
    public FinderServer? Server { get; private set; }

    /// <summary>The client half; null on the server.</summary>
    public FinderClient? Client { get; private set; }

    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        api.RegisterBlockClass("BlockTranslocatorFinder", typeof(BlockTranslocatorFinder));
        api.RegisterBlockEntityClass("TranslocatorFinder", typeof(BlockEntityTranslocatorFinder));
        api.Network.RegisterChannel(ChannelName).RegisterMessageType<FinderSignalPacket>();
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        base.StartServerSide(sapi);
        FinderConfig config;
        try
        {
            config = sapi.LoadModConfig<FinderConfig>(FinderConfig.FileName) ?? new FinderConfig();
        }
        catch (Exception e)
        {
            sapi.Logger.Error("[nf3ttranslocatorlocator] could not read ModConfig/{0}, using defaults: {1}", FinderConfig.FileName, e.Message);
            config = new FinderConfig();
        }
        sapi.StoreModConfig(config, FinderConfig.FileName);

        Server = new FinderServer(sapi, config, sapi.Network.GetChannel(ChannelName));
    }

    public override void StartClientSide(ICoreClientAPI capi)
    {
        base.StartClientSide(capi);
        var client = new FinderClient(capi);
        Client = client;
        capi.Network.GetChannel(ChannelName).SetMessageHandler<FinderSignalPacket>(client.OnPacket);
    }
}
