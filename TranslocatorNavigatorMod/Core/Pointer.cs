namespace Nf3t.VintageStory.Common;

/// <summary>What a direction arrow shows: nothing, a turn (clockwise from straight ahead), that the target is steeply below
/// or above (nearly straight down or up), or both: steeply below/above and off to one side.</summary>
public enum PointerKind
{
    None,
    Turn,
    Below,
    Above,
    BelowTurn,
    AboveTurn
}

/// <summary>A direction arrow's content; <see cref="Angle"/> (radians, clockwise from straight ahead) for the kinds with a turn.</summary>
public readonly record struct Pointer(PointerKind Kind, double Angle = 0)
{
    /// <summary>Whether <see cref="Angle"/> means anything.</summary>
    public bool HasTurn => Kind is PointerKind.Turn or PointerKind.BelowTurn or PointerKind.AboveTurn;

    /// <summary>Steeply below or above, with or without a turn.</summary>
    public bool IsSteep => Kind is PointerKind.Below or PointerKind.Above or PointerKind.BelowTurn or PointerKind.AboveTurn;

    public static readonly Pointer None = new(PointerKind.None);

    /// <summary>A target this steeply below or above (degrees from level) shows as below/above instead of a turn: its compass
    /// direction is no help then, and swings wildly with every step.</summary>
    public const double SteepDegrees = 60;

    /// <summary>Once shown as below/above, it stays so until the target is less steep than this (so the arrow does not flicker
    /// at the threshold).</summary>
    public const double SteepReleaseDegrees = 50;

    /// <summary>A steep target this far to the side (blocks, horizontally) also shows which way (<see cref="PointerKind.BelowTurn"/>);
    /// nearer, straight below/above only, as its direction would swing with every step. Dropped again under
    /// <see cref="SideReleaseBlocks"/>.</summary>
    public const double SideBlocks = 2.5, SideReleaseBlocks = 1.5;

    /// <summary>
    /// The arrow for a target at offset (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>) from a player
    /// looking along (<paramref name="fx"/>, <paramref name="fz"/>): the horizontal part of the view vector
    /// (<c>EntityPos.GetViewVector()</c>; its length doesn't matter, so looking steeply down still works). Not the yaw on its own:
    /// the player's pitch is stored around π, which turns the view's horizontal direction round.
    /// <paramref name="previous"/> is what the arrow shows now, for the hysteresis.
    /// </summary>
    public static Pointer For(double fx, double fz, double dx, double dy, double dz, Pointer previous)
    {
        var horizontal = Math.Sqrt(dx * dx + dz * dz);
        if (horizontal < 1e-6 && Math.Abs(dy) < 1e-6) return None;

        var elevation = Math.Atan2(dy, horizontal) * 180 / Math.PI;
        var turn = Bearing.Relative(fx, fz, dx, dz);
        var steep = previous.IsSteep ? SteepReleaseDegrees : SteepDegrees;
        if (Math.Abs(elevation) >= steep)
        {
            var side = previous.Kind is PointerKind.BelowTurn or PointerKind.AboveTurn ? SideReleaseBlocks : SideBlocks;
            if (horizontal >= side && turn is { } st)
                return new Pointer(dy < 0 ? PointerKind.BelowTurn : PointerKind.AboveTurn, st);
            return new Pointer(dy < 0 ? PointerKind.Below : PointerKind.Above);
        }

        return turn is { } t ? new Pointer(PointerKind.Turn, t) : previous;
    }
}
