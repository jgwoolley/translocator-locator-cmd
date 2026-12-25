using Nf3t.VintageStory.Common;

namespace Nf3t.VintageStory.TranslocatorSharing;

public enum ShareRequestResult
{
    /// <summary>Pass the request on to the other player.</summary>
    Sent,

    /// <summary>This player asked the other one a moment ago (and got no answer yet, or a no).</summary>
    AlreadyAsked,

    /// <summary>The other player had asked this one already, so both agree: the lists can be exchanged.</summary>
    Agreed
}

/// <summary>
/// The server's rules for sharing translocators: who asked whom, and who may send a list to whom. A list is only passed on
/// between two players of whom one asked and the other said yes, once in each direction. Players are identified by their UID;
/// times are milliseconds of any steady clock.
/// </summary>
public class ShareBroker
{
    private readonly record struct Request(long ExpiresAt, bool Declined);

    private readonly record struct Transfer(long ExpiresAt, int EntriesLeft);

    private readonly Dictionary<(string From, string To), Request> requests = new();
    private readonly Dictionary<(string From, string To), Transfer> transfers = new();

    /// <summary><paramref name="from"/> asks <paramref name="to"/> to share.</summary>
    public ShareRequestResult Ask(string from, string to, long now)
    {
        Prune(now);
        if (requests.TryGetValue((to, from), out var reverse) && !reverse.Declined)
        {
            Agree(to, from, now);
            return ShareRequestResult.Agreed;
        }

        return requests.TryAdd((from, to), new Request(now + ShareLimits.RequestLifetimeMs, false))
            ? ShareRequestResult.Sent
            : ShareRequestResult.AlreadyAsked;
    }

    /// <summary><paramref name="to"/> answers the request of <paramref name="from"/>. False if there is no such request (any
    /// more), and then nothing may be exchanged.</summary>
    public bool Answer(string to, string from, bool accept, long now)
    {
        Prune(now);
        if (!requests.TryGetValue((from, to), out var request) || request.Declined) return false;
        if (accept) Agree(from, to, now);
        else requests[(from, to)] = request with { Declined = true };
        return true;
    }

    /// <summary>Whether a packet with <paramref name="count"/> translocators may be passed on. The permission ends with the
    /// <paramref name="last"/> packet of the list, or with the first one that is not allowed.</summary>
    public bool AllowPacket(string from, string to, int count, bool last, long now)
    {
        Prune(now);
        if (!transfers.TryGetValue((from, to), out var transfer)) return false;
        var allowed = count <= ShareLimits.EntriesPerPacket && count <= transfer.EntriesLeft;
        if (allowed && !last) transfers[(from, to)] = transfer with { EntriesLeft = transfer.EntriesLeft - count };
        else transfers.Remove((from, to));
        return allowed;
    }

    /// <summary>Forgets a player who left. Requests they were refused stay until they expire, so leaving and coming back is no way
    /// round the wait.</summary>
    public void Forget(string player)
    {
        foreach (var (key, request) in requests)
            if (!request.Declined && (key.From == player || key.To == player))
                requests.Remove(key);
        foreach (var key in transfers.Keys)
            if (key.From == player || key.To == player)
                transfers.Remove(key);
    }

    private void Agree(string from, string to, long now)
    {
        requests.Remove((from, to));
        requests.Remove((to, from));
        var transfer = new Transfer(now + ShareLimits.TransferLifetimeMs, ShareLimits.MaxEntries);
        transfers[(from, to)] = transfer;
        transfers[(to, from)] = transfer;
    }

    private void Prune(long now)
    {
        foreach (var (key, request) in requests)
            if (request.ExpiresAt <= now)
                requests.Remove(key);
        foreach (var (key, transfer) in transfers)
            if (transfer.ExpiresAt <= now)
                transfers.Remove(key);
    }
}
