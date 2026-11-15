namespace Nf3t.VintageStory.Common;

/// <summary>Where the player is being guided, kept per world so the guidance carries on after the game is closed: the route is
/// planned again from wherever the player is when they come back.</summary>
public sealed record SavedGuidance(SimplePos Goal, string? Label);
