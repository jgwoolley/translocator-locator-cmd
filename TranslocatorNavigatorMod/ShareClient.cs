using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// The client half of sharing translocators: the <c>.tlshare</c> commands, the request shown in chat with links to accept or
/// decline it, and sending and receiving the lists. This player's list is only sent after they asked for the exchange or
/// accepted it, see <see cref="ShareConsent"/>. Clients can't reach each other directly, so the server needs the Translocator
/// Sharing mod; without it only <c>.tlshare ask</c> does not work.
/// </summary>
public class ShareClient
{
    private const string LinkProtocol = "tlshare";

    private readonly ICoreClientAPI capi;
    private readonly IClientNetworkChannel channel;
    private readonly Func<Context?> getContext;
    private readonly ShareConsent consent = new();

    // Per player whose list is arriving: how many translocators so far, and how many of them told something new.
    private readonly Dictionary<string, (int Received, int Added, int Linked)> progress = new();

    public ShareClient(ICoreClientAPI capi, IClientNetworkChannel channel, Func<Context?> getContext)
    {
        this.capi = capi;
        this.channel = channel;
        this.getContext = getContext;
        channel.SetMessageHandler<ShareRequestPacket>(OnInvited);
        channel.SetMessageHandler<ShareStatusPacket>(OnStatus);
        channel.SetMessageHandler<ShareListPacket>(OnList);
        capi.RegisterLinkProtocol(LinkProtocol, OnLink);
        CreateCommand();
    }

    private static long Now => Environment.TickCount64;

    private void CreateCommand()
    {
        var parsers = capi.ChatCommands.Parsers;
        capi.ChatCommands.Create("tlshare")
            .WithDescription("Exchanges known translocators with another player, if they accept. Lists the requests waiting for your answer.")
            .HandleWith(_ => ListInvites())
            .BeginSubCommand("ask")
            .WithDescription("Asks a player to exchange translocators. If they accept, you both get each other's full list for this world.")
            .WithArgs(parsers.Word("player"))
            .HandleWith(args => Ask((string)args[0]))
            .EndSubCommand()
            .BeginSubCommand("accept")
            .WithDescription("Accepts a request: you both get each other's full list. The player can be left out if only one asked.")
            .WithArgs(parsers.OptionalWord("player"))
            .HandleWith(args => AnswerByName(args[0] as string, true))
            .EndSubCommand()
            .BeginSubCommand("decline")
            .WithDescription("Declines a request; nothing is sent. The player can be left out if only one asked.")
            .WithArgs(parsers.OptionalWord("player"))
            .HandleWith(args => AnswerByName(args[0] as string, false))
            .EndSubCommand();
    }

    private TextCommandResult ListInvites()
    {
        var invites = consent.Invites(Now);
        return TextCommandResult.Success(invites.Count == 0
            ? "Nobody is asking to share translocators. Use .tlshare ask [player] to ask someone."
            : string.Join("\n", invites.Select(i => $"{Clean(i.Name)} wants to share translocators: {AnswerLinks(i.Uid)}")));
    }

    private TextCommandResult Ask(string name)
    {
        if (!channel.Connected)
            return TextCommandResult.Error(
                "This server does not have the Translocator Sharing mod, so translocators can't be shared here.");

        var player = capi.World.AllOnlinePlayers
            .FirstOrDefault(p => string.Equals(p.PlayerName, name, StringComparison.OrdinalIgnoreCase));
        if (player == null) return TextCommandResult.Error($"There is no player called {Clean(name)} online.");
        if (player.PlayerUID == capi.World.Player.PlayerUID)
            return TextCommandResult.Error("You already know your own translocators.");

        // They asked first: this is a yes.
        if (consent.Invites(Now).Any(i => i.Uid == player.PlayerUID)) return Answer(player.PlayerUID, true);

        consent.Asked(player.PlayerUID, Now);
        channel.SendPacket(new ShareRequestPacket { PlayerUid = player.PlayerUID });
        return TextCommandResult.Success(
            $"Asked {Clean(player.PlayerName)} to share translocators (they need Translocator Navigator too). If they accept within " +
            $"{ShareLimits.RequestLifetimeMs / 60_000} minutes, you both get each other's full list for this world.");
    }

    private TextCommandResult AnswerByName(string? name, bool accept)
    {
        var invites = consent.Invites(Now);
        if (!string.IsNullOrWhiteSpace(name))
            invites = invites.Where(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
        return invites.Count switch
        {
            0 => TextCommandResult.Error("There is no such request to share translocators (any more)."),
            1 => Answer(invites[0].Uid, accept),
            _ => TextCommandResult.Error("Several players are asking, say which one: " +
                                         string.Join(", ", invites.Select(i => Clean(i.Name))) + ".")
        };
    }

    private TextCommandResult Answer(string uid, bool accept)
    {
        if (!consent.Answer(uid, accept, Now))
            return TextCommandResult.Error("There is no such request to share translocators (any more).");
        channel.SendPacket(new ShareAnswerPacket { RequesterUid = uid, Accept = accept });
        return TextCommandResult.Success(accept
            ? "Accepted, exchanging translocators..."
            : "Declined. None of your translocators were sent.");
    }

    // Link format: tlshare://accept/url-encoded-uid or tlshare://decline/url-encoded-uid
    private void OnLink(LinkTextComponent link)
    {
        var parts = link.Href.Replace(LinkProtocol + "://", "").Split('/', 2);
        if (parts.Length != 2 || parts[0] is not ("accept" or "decline")) return;
        Show(Answer(Uri.UnescapeDataString(parts[1]), parts[0] == "accept").StatusMessage);
    }

    private static string AnswerLinks(string uid)
    {
        var id = Uri.EscapeDataString(uid);
        return $"<a href=\"{LinkProtocol}://accept/{id}\">Accept</a> or <a href=\"{LinkProtocol}://decline/{id}\">Decline</a>";
    }

    private void OnInvited(ShareRequestPacket packet)
    {
        consent.Invited(packet.PlayerUid, packet.PlayerName, Now);
        Show($"<strong>{Clean(packet.PlayerName)}</strong> wants to share translocators. If you accept, they get your full list for " +
             $"this world ({getContext()?.KnownTranslocators.Count ?? 0} translocators) and you get theirs. {AnswerLinks(packet.PlayerUid)}");
    }

    private void OnStatus(ShareStatusPacket packet)
    {
        var name = packet.PlayerName == "" ? "That player" : Clean(packet.PlayerName);
        switch (packet.Status)
        {
            case ShareStatus.Agreed:
                SendList(packet.PlayerUid, name);
                break;
            case ShareStatus.Declined:
                consent.Withdraw(packet.PlayerUid);
                Show($"{name} declined to share translocators.");
                break;
            case ShareStatus.AlreadyAsked:
                // The first request may still be waiting for an answer, so it still counts as a yes.
                Show($"You asked {name} a moment ago already, wait a little before asking again.");
                break;
            case ShareStatus.Offline:
                consent.Withdraw(packet.PlayerUid);
                Show($"{name} is not online, no translocators were shared.");
                break;
            case ShareStatus.Expired:
                consent.Withdraw(packet.PlayerUid);
                Show($"The request of {name} has expired, no translocators were shared.");
                break;
        }
    }

    private void SendList(string uid, string name)
    {
        if (!consent.Begin(uid, Now))
        {
            capi.Logger.Warning("[Translocator Navigator] Not sending translocators to {0}: you did not agree to it.", name);
            return;
        }

        progress.Remove(uid);
        var known = getContext()?.KnownTranslocators;
        var entries = known == null ? [] : known.Select(k => new TranslocatorEntry(k.Key, k.Value)).ToList();
        var sent = entries.Count <= ShareLimits.MaxEntries ? entries : entries.GetRange(0, ShareLimits.MaxEntries);
        foreach (var packet in ShareListPacket.Split(uid, sent)) channel.SendPacket(packet);
        Show(sent.Count == entries.Count
            ? $"Sent {sent.Count} translocator(s) to {name}."
            : $"Sent {sent.Count} of your {entries.Count} translocators to {name}: more can't be shared.");
    }

    private void OnList(ShareListPacket packet)
    {
        if (getContext() is not { } context || !consent.Receive(packet.PlayerUid, packet.Last, Now)) return;

        var entries = packet.Entries ?? [];
        var (added, linked) = context.Import(entries.Select(e => e.ToEntry()));
        var total = progress.GetValueOrDefault(packet.PlayerUid);
        total = (total.Received + entries.Count, total.Added + added, total.Linked + linked);
        progress[packet.PlayerUid] = total;
        if (!packet.Last) return;

        progress.Remove(packet.PlayerUid);
        Show($"Received {total.Received} translocator(s) from {Clean(packet.PlayerName)}: {total.Added} new to you" +
             (total.Linked > 0 ? $", and the destination of {total.Linked} you knew already" : "") + ".");
    }

    private void Show(string message)
    {
        capi.ShowChatMessage($"Translocator Navigator: {message}");
    }

    /// <summary>Removes characters that could be read as chat markup.</summary>
    private static string Clean(string text)
    {
        return new string(text.Where(c => !char.IsControl(c) && c is not ('<' or '>' or '&' or '"')).ToArray());
    }
}
