namespace Nf3t.VintageStory.MapSharing;

/// <summary>
/// The server's rules for showing places to other players: how often a player may ask, and whose answer is still expected.
/// Players are identified by their UID; times are milliseconds of any steady clock.
/// </summary>
public class LocationRequests
{
    /// <summary>The wait before asking the same player (or everyone) again.</summary>
    public const long WaitMs = 5_000;

    /// <summary>The wait after the other player declined. Until then shares with everyone skip them, too.</summary>
    public const long DeclinedWaitMs = 120_000;

    /// <summary>The player who asked is told about an answer that comes within this long.</summary>
    public const long AnswerLifetimeMs = 600_000;

    private const string Everyone = "";

    private readonly record struct Request(long NextAt, long AnswerUntil, bool Declined);

    private readonly Dictionary<(string From, string To), Request> requests = new();

    /// <summary>Whether <paramref name="from"/> may show a place to <paramref name="to"/> now. If so, it is taken as asked.</summary>
    public bool Ask(string from, string to, long now)
    {
        Prune(now);
        if (requests.TryGetValue((from, to), out var last) && last.NextAt > now) return false;
        requests[(from, to)] = new Request(now + WaitMs, now + AnswerLifetimeMs, false);
        return true;
    }

    /// <summary>Whether <paramref name="from"/> may show a place to everyone now. If so, it is taken as done.</summary>
    public bool AskEveryone(string from, long now)
    {
        return Ask(from, Everyone, now);
    }

    /// <summary>Whether <paramref name="to"/> declined a place from <paramref name="from"/> a short while ago.</summary>
    public bool DeclinedLately(string from, string to, long now)
    {
        return requests.TryGetValue((from, to), out var last) && last.Declined && last.NextAt > now;
    }

    /// <summary><paramref name="to"/> answers the last request of <paramref name="from"/>. False if no answer is expected (any
    /// more), so that nobody can send answers nobody asked for.</summary>
    public bool Answer(string to, string from, bool shown, long now)
    {
        Prune(now);
        if (to == Everyone || !requests.TryGetValue((from, to), out var request) || request.AnswerUntil <= now) return false;
        requests[(from, to)] = new Request(shown ? request.NextAt : now + DeclinedWaitMs, now, !shown);
        return true;
    }

    private void Prune(long now)
    {
        foreach (var (key, request) in requests)
            if (request.NextAt <= now && request.AnswerUntil <= now)
                requests.Remove(key);
    }
}
