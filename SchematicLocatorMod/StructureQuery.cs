#nullable enable

using System.Collections.Generic;
using ProtoBuf;

namespace Nf3t.VintageStory.SchematicLocator;

/// <summary>Client -> server: <c>.structures</c> (empty <see cref="Filter"/>), <c>.liststructure</c> or <c>.navstructure</c>.</summary>
[ProtoContract]
public class StructureQueryRequest
{
    /// <summary>Part of a structure code, or a pattern with <c>*</c>; empty lists every kind.</summary>
    [ProtoMember(1)] public string Filter { get; set; } = "";

    /// <summary>Blocks around the player; 0 or less uses the default.</summary>
    [ProtoMember(2)] public int Radius { get; set; }

    /// <summary><c>.navstructure</c>: show the results in Translocator Navigator's locations window rather than chat.</summary>
    [ProtoMember(3)] public bool ForNavigator { get; set; }
}

/// <summary>Server -> client: for <c>.structures</c> (and errors) the text to show in chat; for a search the structures found,
/// nearest first, which the client shows in chat (<see cref="StructureCommands.ChatText"/>) or in Translocator Navigator's
/// locations window.</summary>
[ProtoContract]
public class StructureQueryResult
{
    [ProtoMember(1)] public bool Success { get; set; }
    [ProtoMember(2)] public string Text { get; set; } = "";

    [ProtoMember(3)] public string Filter { get; set; } = "";
    [ProtoMember(4)] public List<FoundStructure> Structures { get; set; } = [];

    /// <summary>How many matched (<see cref="Structures"/> holds the nearest of them).</summary>
    [ProtoMember(5)] public int Total { get; set; }

    [ProtoMember(6)] public int Radius { get; set; }

    /// <summary>Echoes the request's <see cref="StructureQueryRequest.ForNavigator"/>.</summary>
    [ProtoMember(7)] public bool ForNavigator { get; set; }
}

/// <summary>One structure found by a search: its kind and code, the middle of its box (absolute), and how far away.</summary>
[ProtoContract]
public class FoundStructure
{
    [ProtoMember(1)] public string Kind { get; set; } = "";
    [ProtoMember(2)] public string Code { get; set; } = "";
    [ProtoMember(3)] public int X { get; set; }
    [ProtoMember(4)] public int Y { get; set; }
    [ProtoMember(5)] public int Z { get; set; }
    [ProtoMember(6)] public int Distance { get; set; }
    [ProtoMember(7)] public string Direction { get; set; } = "";
}
