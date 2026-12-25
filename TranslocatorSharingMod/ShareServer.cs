using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorSharing;

/// <summary>
/// The server half of sharing translocators: passes requests, answers and lists between two players, by the rules of
/// <see cref="ShareBroker"/>. It keeps no list itself. Who sent a packet is taken from the connection, never from the packet.
/// </summary>
public class ShareServer
{
    private readonly ICoreServerAPI sapi;
    private readonly IServerNetworkChannel channel;
    private readonly ShareBroker broker = new();

    public ShareServer(ICoreServerAPI sapi, IServerNetworkChannel channel)
    {
        this.sapi = sapi;
        this.channel = channel;
        Handle<ShareRequestPacket>(OnRequest);
        Handle<ShareAnswerPacket>(OnAnswer);
        Handle<ShareListPacket>(OnList);
        sapi.Event.PlayerDisconnect += player => broker.Forget(player.PlayerUID);
    }

    /// <summary>The game hands over null for a packet without data; the mod's client never sends one.</summary>
    private void Handle<T>(Action<IServerPlayer, T> handler) where T : class
    {
        channel.SetMessageHandler<T>((player, packet) =>
        {
            if (packet != null) handler(player, packet);
        });
    }

    private static long Now => Environment.TickCount64;

    private void OnRequest(IServerPlayer from, ShareRequestPacket packet)
    {
        if (packet.PlayerUid == from.PlayerUID) return;
        if (Online(packet.PlayerUid) is not { } to)
        {
            SendStatus(from, ShareStatus.Offline, packet.PlayerUid, "");
            return;
        }

        switch (broker.Ask(from.PlayerUID, to.PlayerUID, Now))
        {
            case ShareRequestResult.Sent:
                channel.SendPacket(new ShareRequestPacket { PlayerUid = from.PlayerUID, PlayerName = from.PlayerName }, to);
                break;
            case ShareRequestResult.AlreadyAsked:
                SendStatus(from, ShareStatus.AlreadyAsked, to.PlayerUID, to.PlayerName);
                break;
            case ShareRequestResult.Agreed:
                StartExchange(from, to);
                break;
        }
    }

    private void OnAnswer(IServerPlayer from, ShareAnswerPacket packet)
    {
        var requester = Online(packet.RequesterUid);
        if (!broker.Answer(from.PlayerUID, packet.RequesterUid, packet.Accept, Now) || requester == null)
        {
            if (packet.Accept)
                SendStatus(from, requester == null ? ShareStatus.Offline : ShareStatus.Expired, packet.RequesterUid,
                    requester?.PlayerName ?? "");
            return;
        }

        if (packet.Accept) StartExchange(from, requester);
        else SendStatus(requester, ShareStatus.Declined, from.PlayerUID, from.PlayerName);
    }

    private void OnList(IServerPlayer from, ShareListPacket packet)
    {
        if (!broker.AllowPacket(from.PlayerUID, packet.PlayerUid, packet.Entries?.Count ?? 0, packet.Last, Now))
        {
            sapi.Logger.Debug("[Translocator Sharing] Dropped a translocator list from {0}: not agreed, or too long.",
                from.PlayerName);
            return;
        }

        if (Online(packet.PlayerUid) is not { } to) return;
        channel.SendPacket(new ShareListPacket
        {
            PlayerUid = from.PlayerUID,
            PlayerName = from.PlayerName,
            Entries = packet.Entries,
            Last = packet.Last
        }, to);
    }

    private void StartExchange(IServerPlayer a, IServerPlayer b)
    {
        SendStatus(a, ShareStatus.Agreed, b.PlayerUID, b.PlayerName);
        SendStatus(b, ShareStatus.Agreed, a.PlayerUID, a.PlayerName);
    }

    private void SendStatus(IServerPlayer to, ShareStatus status, string playerUid, string playerName)
    {
        channel.SendPacket(new ShareStatusPacket { Status = status, PlayerUid = playerUid, PlayerName = playerName }, to);
    }

    private IServerPlayer? Online(string uid)
    {
        return sapi.World.AllOnlinePlayers.FirstOrDefault(p => p.PlayerUID == uid) is IServerPlayer
            { ConnectionState: EnumClientState.Playing } player
            ? player
            : null;
    }
}
