using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.MapSharing;

/// <summary>
/// The server half of sharing translocators: passes requests, answers and lists between two players, by the rules of
/// <see cref="ShareBroker"/>. It keeps no list itself. Who sent a packet is taken from the connection, never from the packet.
/// </summary>
public class ShareServer
{
    private readonly ICoreServerAPI sapi;
    private readonly IServerNetworkChannel channel;
    private readonly SharingPlayers players;
    private readonly ShareBroker broker = new();

    public ShareServer(ICoreServerAPI sapi, IServerNetworkChannel channel, SharingPlayers players)
    {
        this.sapi = sapi;
        this.channel = channel;
        this.players = players;
        channel.OnPacket<ShareRequestPacket>(OnRequest);
        channel.OnPacket<ShareAnswerPacket>(OnAnswer);
        channel.OnPacket<ShareListPacket>(OnList);
        sapi.Event.PlayerDisconnect += player => broker.Forget(player.PlayerUID);
    }

    private static long Now => Environment.TickCount64;

    private void OnRequest(IServerPlayer from, ShareRequestPacket packet)
    {
        if (packet.PlayerUid == from.PlayerUID) return;
        if (players.Online(packet.PlayerUid) is not { } to)
        {
            SendStatus(from, ShareStatus.Offline, packet.PlayerUid, "");
            return;
        }

        if (!players.HasNavigator(to))
        {
            SendStatus(from, ShareStatus.NoNavigator, to.PlayerUID, to.PlayerName);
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
        var requester = players.Online(packet.RequesterUid);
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
            sapi.Logger.Debug("[Map Sharing] Dropped a translocator list from {0}: not agreed, or too long.",
                from.PlayerName);
            return;
        }

        if (players.Online(packet.PlayerUid) is not { } to) return;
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
}
