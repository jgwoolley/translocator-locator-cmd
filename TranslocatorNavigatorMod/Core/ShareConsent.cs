namespace Nf3t.VintageStory.Common;

/// <summary>Another player's request to share, waiting for this player's answer.</summary>
public readonly record struct ShareInvite(string Uid, string Name);

/// <summary>
/// The client's own record of what this player agreed to: whom they asked, who asked them, and what they answered. The client
/// goes by this and not by what the server says, so the player's list never leaves their computer unless they asked for the
/// exchange or accepted it. Times are milliseconds of any steady clock.
/// </summary>
public class ShareConsent
{
    /// <summary>A yes is kept a little longer than the server keeps the request, as the two clocks start at different
    /// moments.</summary>
    private const long ConsentLifetimeMs = ShareLimits.RequestLifetimeMs + 30_000;

    private readonly Dictionary<string, (string Name, long ExpiresAt)> invites = new();
    private readonly Dictionary<string, long> agreed = new();
    private readonly Dictionary<string, long> receiving = new();

    /// <summary>This player asked <paramref name="uid"/> to share, which is a yes to sending their own list too.</summary>
    public void Asked(string uid, long now)
    {
        agreed[uid] = now + ConsentLifetimeMs;
    }

    public void Invited(string uid, string name, long now)
    {
        invites[uid] = (name, now + ShareLimits.RequestLifetimeMs);
    }

    /// <summary>The requests waiting for an answer, oldest first.</summary>
    public IReadOnlyList<ShareInvite> Invites(long now)
    {
        return invites.Where(i => i.Value.ExpiresAt > now).OrderBy(i => i.Value.ExpiresAt)
            .Select(i => new ShareInvite(i.Key, i.Value.Name)).ToList();
    }

    /// <summary>The player answers a request. False if there is no such request (any more).</summary>
    public bool Answer(string uid, bool accept, long now)
    {
        if (!invites.Remove(uid, out var invite) || invite.ExpiresAt <= now) return false;
        if (accept) agreed[uid] = now + ConsentLifetimeMs;
        return true;
    }

    /// <summary>The other player said no (or is gone): asking them no longer counts as a yes.</summary>
    public void Withdraw(string uid)
    {
        agreed.Remove(uid);
    }

    /// <summary>The server says the exchange with <paramref name="uid"/> starts. True, once, if this player agreed to it: then
    /// their list may be sent and the other one received.</summary>
    public bool Begin(string uid, long now)
    {
        if (!agreed.Remove(uid, out var expiresAt) || expiresAt <= now) return false;
        invites.Remove(uid);
        receiving[uid] = now + ShareLimits.TransferLifetimeMs;
        return true;
    }

    /// <summary>Whether a part of the list of <paramref name="uid"/> may be added to the known translocators; the
    /// <paramref name="last"/> part ends it.</summary>
    public bool Receive(string uid, bool last, long now)
    {
        if (!receiving.TryGetValue(uid, out var expiresAt)) return false;
        var allowed = expiresAt > now;
        if (last || !allowed) receiving.Remove(uid);
        return allowed;
    }
}
