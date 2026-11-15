#nullable enable

using Nf3t.VintageStory.Common;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>A place listed in the locations window, e.g. a block found by Translocator Locator.</summary>
/// <param name="Name">What is there, e.g. "Translocator" or "Native copper ore".</param>
/// <param name="Pos">Absolute world position.</param>
/// <param name="Detail">Optional extra text after the coordinates, e.g. "x12" or "leads to 120, 72, -45".</param>
public record NavigatorLocation(string Name, SimplePos Pos, string? Detail = null);
