using ProtoBuf;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>Server to client: what the player's lantern senses. Sent when it starts or stops searching and when the target
/// changes, not continuously: the client works out the meter from the position.</summary>
[ProtoContract]
public class FinderSignalPacket
{
    /// <summary>False: the lantern stopped searching (put away, or out of charge); hide everything.</summary>
    [ProtoMember(1)] public bool Searching { get; set; }

    /// <summary>Whether there is a broken translocator to sense (X, Y, Z).</summary>
    [ProtoMember(2)] public bool Found { get; set; }

    [ProtoMember(3)] public int X { get; set; }
    [ProtoMember(4)] public int Y { get; set; }
    [ProtoMember(5)] public int Z { get; set; }

    /// <summary>A lang key to show the player (e.g. why the target changed), or null.</summary>
    [ProtoMember(6)] public string? Notice { get; set; }

    [ProtoMember(7)] public double ConeFarDegrees { get; set; }
    [ProtoMember(8)] public double ConeNearDegrees { get; set; }
    [ProtoMember(9)] public double FarDistance { get; set; }
    [ProtoMember(10)] public double NearDistance { get; set; }
    [ProtoMember(11)] public double ArrowRange { get; set; }
}
