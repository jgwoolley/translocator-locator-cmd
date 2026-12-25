using Nf3t.VintageStory.Common;
using Nf3t.VintageStory.TranslocatorShortestPath;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.MapSharing;

/// <summary>
/// Passes places on the map from one player to another (or to everyone), and their answer back, by the rules of
/// <see cref="LocationRequests"/>. Players without Translocator Navigator get a chat message with the game's own
/// <c>worldmap://</c> link instead, which needs no mod.
/// </summary>
public class LocationServer
{
    private readonly ICoreServerAPI sapi;
    private readonly IServerNetworkChannel channel;
    private readonly SharingPlayers players;
    private readonly LocationRequests requests = new();

    public LocationServer(ICoreServerAPI sapi, IServerNetworkChannel channel, SharingPlayers players)
    {
        this.sapi = sapi;
        this.channel = channel;
        this.players = players;
        channel.OnPacket<LocationPacket>(OnLocation);
        channel.OnPacket<LocationAnswerPacket>(OnAnswer);
    }

    private static long Now => Environment.TickCount64;

    private void OnLocation(IServerPlayer from, LocationPacket packet)
    {
        // The sender is taken from the connection, never from the packet.
        var location = new LocationPacket
        {
            PlayerUid = from.PlayerUID, PlayerName = from.PlayerName,
            X = packet.X, Y = packet.Y, Z = packet.Z, Name = ShareText.Clean(packet.Name),
            Everyone = packet.Everyone
        };

        if (packet.Everyone)
        {
            if (!requests.AskEveryone(from.PlayerUID, Now))
            {
                Answer(from, LocationAnswer.TooSoon, null);
                return;
            }

            foreach (var other in players.Online().ToList())
                if (other.PlayerUID != from.PlayerUID && !requests.DeclinedLately(from.PlayerUID, other.PlayerUID, Now))
                    Deliver(location, other);
            return;
        }

        if (packet.PlayerUid == from.PlayerUID) return;
        if (players.Online(packet.PlayerUid) is not { } to) Answer(from, LocationAnswer.Offline, null);
        else if (!requests.Ask(from.PlayerUID, to.PlayerUID, Now)) Answer(from, LocationAnswer.TooSoon, to);
        else if (!Deliver(location, to)) Answer(from, LocationAnswer.SentAsLink, to);
    }

    /// <summary>False if the player only got a link in chat.</summary>
    private bool Deliver(LocationPacket location, IServerPlayer to)
    {
        if (players.HasNavigator(to))
        {
            channel.SendPacket(location, to);
            return true;
        }

        var spawn = sapi.World.DefaultSpawnPosition.AsBlockPos;
        to.SendMessage(GlobalConstants.GeneralChatGroup,
            ShareText.WorldMapMessage(location.PlayerName, new SimplePos(location.X, location.Y, location.Z), location.Name,
                new SimplePos(spawn.X, spawn.Y, spawn.Z)), EnumChatType.Notification);
        return false;
    }

    private void OnAnswer(IServerPlayer from, LocationAnswerPacket packet)
    {
        if (packet.Answer is not (LocationAnswer.Shown or LocationAnswer.Declined)) return;
        if (!requests.Answer(from.PlayerUID, packet.PlayerUid, packet.Answer == LocationAnswer.Shown, Now)) return;
        if (players.Online(packet.PlayerUid) is { } asker) Answer(asker, packet.Answer, from);
    }

    private void Answer(IServerPlayer to, LocationAnswer answer, IServerPlayer? about)
    {
        channel.SendPacket(new LocationAnswerPacket
        {
            Answer = answer, PlayerUid = about?.PlayerUID ?? "", PlayerName = about?.PlayerName ?? ""
        }, to);
    }
}
