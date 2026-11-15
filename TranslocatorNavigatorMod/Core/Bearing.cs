namespace Nf3t.VintageStory.Common;

/// <summary>Directions on the ground plane, with the game's axes: x is east, z is south.</summary>
public static class Bearing
{
    /// <summary>
    /// The turn from the direction the player looks, (<paramref name="fx"/>, <paramref name="fz"/>), to the target
    /// offset (<paramref name="dx"/>, <paramref name="dz"/>), in radians, clockwise seen from above: 0 is straight
    /// ahead, positive is to the right, ±π is behind. Null when either vector is (nearly) zero, e.g. when looking
    /// straight down or standing on the target.
    /// </summary>
    public static double? Relative(double fx, double fz, double dx, double dz)
    {
        if (fx * fx + fz * fz < 1e-6 || dx * dx + dz * dz < 1e-6) return null;
        // Seen from above with north up, the right of (fx, fz) is (-fz, fx): looking north (0, -1), right is east (1, 0).
        var ahead = dx * fx + dz * fz;
        var right = dx * -fz + dz * fx;
        return Math.Atan2(right, ahead);
    }

    /// <summary>
    /// The angle between the direction the player looks, (<paramref name="fx"/>, <paramref name="fy"/>, <paramref name="fz"/>),
    /// and the target offset (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>), up and down included, in
    /// radians from 0 (straight at it) to π (straight away). Null when either vector is (nearly) zero, e.g. standing on the target.
    /// </summary>
    public static double? Off(double fx, double fy, double fz, double dx, double dy, double dz)
    {
        var f = Math.Sqrt(fx * fx + fy * fy + fz * fz);
        var d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (f < 1e-3 || d < 1e-3) return null;
        return Math.Acos(Math.Clamp((fx * dx + fy * dy + fz * dz) / (f * d), -1, 1));
    }
}
