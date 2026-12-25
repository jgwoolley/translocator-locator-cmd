using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.MapSharing;

/// <summary>The players who are online, and which of them have Translocator Navigator (their client says so when they join).</summary>
public class SharingPlayers
{
    private readonly ICoreServerAPI sapi;
    private readonly HashSet<string> withNavigator = new();

    public SharingPlayers(ICoreServerAPI sapi, IServerNetworkChannel channel)
    {
        this.sapi = sapi;
        channel.OnPacket<ShareHelloPacket>((player, _) => withNavigator.Add(player.PlayerUID));
        sapi.Event.PlayerDisconnect += player => withNavigator.Remove(player.PlayerUID);
    }

    public bool HasNavigator(IServerPlayer player)
    {
        return withNavigator.Contains(player.PlayerUID);
    }

    public IEnumerable<IServerPlayer> Online()
    {
        return sapi.World.AllOnlinePlayers.OfType<IServerPlayer>().Where(p => p.ConnectionState == EnumClientState.Playing);
    }

    public IServerPlayer? Online(string uid)
    {
        return Online().FirstOrDefault(p => p.PlayerUID == uid);
    }
}

public static class ChannelExtensions
{
    /// <summary>Handles a message from clients. The game hands over null for one without data, which Translocator Navigator never
    /// sends; it is ignored.</summary>
    public static void OnPacket<T>(this IServerNetworkChannel channel, Action<IServerPlayer, T> handler) where T : class
    {
        channel.SetMessageHandler<T>((player, packet) =>
        {
            if (packet != null) handler(player, packet);
        });
    }
}
