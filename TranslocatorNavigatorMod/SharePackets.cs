using Nf3t.VintageStory.Common;
using ProtoBuf;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// The network channel for sharing translocators, between Translocator Navigator (clients) and Translocator Sharing (server).
/// This file is compiled into both mods.
/// </summary>
public static class ShareChannel
{
    public const string Name = "nf3ttranslocatorsharing";

    /// <summary>The game numbers messages in the order they are registered, so both mods use this. Only ever add new ones at the
    /// end: the two mods can be of different ages.</summary>
    public static void RegisterMessages(INetworkChannel channel)
    {
        channel.RegisterMessageType(typeof(ShareRequestPacket));
        channel.RegisterMessageType(typeof(ShareAnswerPacket));
        channel.RegisterMessageType(typeof(ShareStatusPacket));
        channel.RegisterMessageType(typeof(ShareListPacket));
    }
}

/// <summary>Client to server: ask a player to share translocators. Server to client: that player asks you.</summary>
[ProtoContract]
public class ShareRequestPacket
{
    /// <summary>The other player: who is asked (to the server), or who asks (to the client).</summary>
    [ProtoMember(1)] public string PlayerUid { get; set; } = "";

    /// <summary>Their name; only set by the server.</summary>
    [ProtoMember(2)] public string PlayerName { get; set; } = "";
}

/// <summary>Client to server: the answer to another player's request.</summary>
[ProtoContract]
public class ShareAnswerPacket
{
    [ProtoMember(1)] public string RequesterUid { get; set; } = "";
    [ProtoMember(2)] public bool Accept { get; set; }
}

public enum ShareStatus
{
    /// <summary>Both players agreed: send your list.</summary>
    Agreed = 0,

    /// <summary>The other player said no.</summary>
    Declined = 1,

    /// <summary>The other player was asked a moment ago already.</summary>
    AlreadyAsked = 2,

    /// <summary>The other player is not online (any more).</summary>
    Offline = 3,

    /// <summary>The request that was answered has expired.</summary>
    Expired = 4
}

/// <summary>Server to client: what became of a request between you and another player.</summary>
[ProtoContract]
public class ShareStatusPacket
{
    [ProtoMember(1)] public ShareStatus Status { get; set; }
    [ProtoMember(2)] public string PlayerUid { get; set; } = "";
    [ProtoMember(3)] public string PlayerName { get; set; } = "";
}

/// <summary>A part of a player's translocator list, passed on by the server.</summary>
[ProtoContract]
public class ShareListPacket
{
    /// <summary>The other player: who gets the list (to the server), or whose list it is (to the client).</summary>
    [ProtoMember(1)] public string PlayerUid { get; set; } = "";

    /// <summary>Their name; only set by the server.</summary>
    [ProtoMember(2)] public string PlayerName { get; set; } = "";

    /// <summary>Null when the list is empty (protobuf does not send empty lists).</summary>
    [ProtoMember(3)] public List<SharedTranslocator>? Entries { get; set; }

    /// <summary>Whether this is the last part.</summary>
    [ProtoMember(4)] public bool Last { get; set; }

    /// <summary>The packets that carry <paramref name="entries"/>, at least one.</summary>
    public static IEnumerable<ShareListPacket> Split(string playerUid, IReadOnlyCollection<TranslocatorEntry> entries)
    {
        var parts = entries.Chunk(ShareLimits.EntriesPerPacket).ToList();
        if (parts.Count == 0) parts.Add([]);
        for (var i = 0; i < parts.Count; i++)
            yield return new ShareListPacket
            {
                PlayerUid = playerUid,
                Entries = parts[i].Select(SharedTranslocator.From).ToList(),
                Last = i == parts.Count - 1
            };
    }
}

/// <summary>A translocator (absolute coordinates) and, if it is known, where it leads.</summary>
[ProtoContract]
public class SharedTranslocator
{
    [ProtoMember(1)] public int X { get; set; }
    [ProtoMember(2)] public int Y { get; set; }
    [ProtoMember(3)] public int Z { get; set; }
    [ProtoMember(4)] public bool HasTarget { get; set; }
    [ProtoMember(5)] public int TargetX { get; set; }
    [ProtoMember(6)] public int TargetY { get; set; }
    [ProtoMember(7)] public int TargetZ { get; set; }

    public static SharedTranslocator From(TranslocatorEntry entry)
    {
        var target = entry.TargetLocation ?? default;
        return new SharedTranslocator
        {
            X = entry.Position.X, Y = entry.Position.Y, Z = entry.Position.Z,
            HasTarget = entry.TargetLocation != null,
            TargetX = target.X, TargetY = target.Y, TargetZ = target.Z
        };
    }

    public TranslocatorEntry ToEntry()
    {
        return new TranslocatorEntry(new SimplePos(X, Y, Z), HasTarget ? new SimplePos(TargetX, TargetY, TargetZ) : null);
    }
}
