namespace Nf3t.VintageStory.Common;

/// <summary>
/// How strongly a hot/cold "signal" (the Navigator's signal display, driven by another mod such as Translocator Locator's Resonance Lantern) reads for
/// a target: no coordinates or distances are shown, only how well the player aims at the target, how close it is, and words for that.
/// <para>
/// Aiming is in 3D (up and down count), so a target deep underground answers to looking down at it. The angle the signal
/// answers to narrows on the way in (far away anywhere near the right direction will do), but never below how big the target
/// looks from where the player is, so close up it widens again. Closeness shows twice: a baseline that rises whichever way the
/// player faces, and how high aiming takes the signal (<see cref="Peak"/>), so sweeping finds the direction and the height of
/// the peak says how close. Within <see cref="ArrivedDistance"/> it is full. Translocator Locator (nf3ttranslocatorlocator) compiles this file into its own assembly
/// too (for its light and hum), so both always agree.
/// </para>
/// </summary>
public sealed record SignalShape(
    double ConeFarDegrees = 60,
    double ConeNearDegrees = 15,
    double FarDistance = 500,
    double NearDistance = 40,
    double ArrowRange = 15)
{
    /// <summary>The default shape (as Translocator Locator's default config).</summary>
    public static readonly SignalShape Defaults = new();

    /// <summary>Slowest and fastest pulse, in pulses per second, at <see cref="FarDistance"/> and at the target.</summary>
    public const double SlowestPulse = 0.4, FastestPulse = 3;

    /// <summary>The target counts as this big (radius, blocks) for aiming: the cone is never narrower than it looks.</summary>
    public const double TargetRadius = 5;

    /// <summary>The widest the cone gets, right next to the target (degrees).</summary>
    public const double WidestConeDegrees = 75;

    /// <summary>Within this many blocks closeness (pulse, baseline, words) changes fastest, so every few blocks show.</summary>
    public const double CloseRange = 50;

    /// <summary>How much of the signal closeness gives on its own, without aiming, right at the target.</summary>
    public const double MaxBaseline = 0.3;

    /// <summary>How high aiming straight at it takes the signal at <see cref="FarDistance"/> or further; it rises to 1 at the target.</summary>
    public const double FarPeak = 0.6;

    /// <summary>This close (blocks) the player is there: the signal is full whichever way they face.</summary>
    public const double ArrivedDistance = 3;

    /// <summary>Facing the right compass direction, whatever the pitch, gives at least this share of the aim (see
    /// <see cref="CompassFacing"/>), so a far target a little below or above still shows when the player turns towards it.</summary>
    public const double CompassBump = 0.5;

    /// <summary>The compass bump is full for targets up to this steep (degrees from level) and gone at
    /// <see cref="CompassFadeEndDegrees"/>, where the arrow shows below/above instead of a direction.</summary>
    public const double CompassFadeStartDegrees = 30, CompassFadeEndDegrees = 60;

    /// <summary>0 at <see cref="NearDistance"/> or closer, 1 at <see cref="FarDistance"/> or further, logarithmic between.</summary>
    public double Farness(double distance)
    {
        var near = Math.Max(1, NearDistance);
        var far = Math.Max(near + 1, FarDistance);
        if (distance <= near) return 0;
        if (distance >= far) return 1;
        return Math.Log(distance / near) / Math.Log(far / near);
    }

    /// <summary>Half the width of the cone the signal answers to, in radians: from <see cref="ConeFarDegrees"/> far away to
    /// <see cref="ConeNearDegrees"/> at <see cref="NearDistance"/>, but never less than the angle <see cref="TargetRadius"/>
    /// takes up from <paramref name="distance"/>.</summary>
    public double ConeHalfAngle(double distance)
    {
        var degrees = ConeNearDegrees + (ConeFarDegrees - ConeNearDegrees) * Farness(distance);
        var looks = Math.Atan(TargetRadius / Math.Max(0.1, distance)) * 180 / Math.PI;
        return Math.Clamp(Math.Max(degrees, Math.Min(looks, WidestConeDegrees)), 1, 180) * Math.PI / 180;
    }

    /// <summary>
    /// 1 when looking straight at the target, falling smoothly to 0 at the edge of the cone and beyond. <paramref name="off"/>
    /// is the angle between the view and the target (<see cref="Bearing.Off"/>, up and down included); null (standing on the
    /// target) counts as facing it.
    /// </summary>
    public double Facing(double? off, double distance)
    {
        if (off is not { } o) return 1;
        var half = ConeHalfAngle(distance);
        var angle = Math.Abs(Math.IEEERemainder(o, 2 * Math.PI));
        if (angle >= half) return 0;
        var c = Math.Cos(Math.PI / 2 * angle / half);
        return c * c;
    }

    /// <summary>0 (at <see cref="FarDistance"/> or further) to 1 (at the target): mostly how far inside
    /// <see cref="CloseRange"/>, with a logarithmic part so far away still changes a little.</summary>
    public double Closeness(double distance)
    {
        var far = 1 - Math.Clamp(Math.Log(Math.Max(1, distance)) / Math.Log(Math.Max(2, FarDistance)), 0, 1);
        var near = Math.Clamp(1 - distance / CloseRange, 0, 1);
        return 0.4 * far + 0.6 * near;
    }

    /// <summary>How high aiming straight at the target takes the signal: <see cref="FarPeak"/> far away, 1 at the target.</summary>
    public double Peak(double distance) => FarPeak + (1 - FarPeak) * Closeness(distance);

    /// <summary>
    /// The aim from the compass direction alone, ignoring pitch: <see cref="CompassBump"/> times how well the horizontal
    /// <paramref name="turn"/> (<see cref="Bearing.Relative"/>) falls in the cone, faded out for steep targets (offset
    /// <paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>).
    /// </summary>
    public double CompassFacing(double? turn, double dx, double dy, double dz)
    {
        if (turn is not { } t) return 0;
        var horizontal = Math.Sqrt(dx * dx + dz * dz);
        var distance = Math.Sqrt(horizontal * horizontal + dy * dy);
        var elevation = Math.Atan2(Math.Abs(dy), horizontal) * 180 / Math.PI;
        var weight = Math.Clamp((CompassFadeEndDegrees - elevation) / (CompassFadeEndDegrees - CompassFadeStartDegrees), 0, 1);
        return CompassBump * weight * Facing(t, distance);
    }

    /// <summary>The signal, 0 to 1: a baseline from closeness alone (up to <see cref="MaxBaseline"/>), and aiming takes it up to
    /// <see cref="Peak"/>; <paramref name="compass"/> (<see cref="CompassFacing"/>) is the least the aim counts for. Full within
    /// <see cref="ArrivedDistance"/>.</summary>
    public double Strength(double? off, double distance, double compass = 0)
    {
        if (distance <= ArrivedDistance) return 1;
        var closeness = Closeness(distance);
        var baseline = MaxBaseline * closeness;
        var peak = FarPeak + (1 - FarPeak) * closeness;
        return baseline + (peak - baseline) * Math.Max(Facing(off, distance), compass);
    }

    /// <summary>The signal for a player looking along (<paramref name="fx"/>, <paramref name="fy"/>, <paramref name="fz"/>) (the view
    /// vector) at a target at offset (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>): 3D aim, with the
    /// compass bump as its floor.</summary>
    public double StrengthFor(double fx, double fy, double fz, double dx, double dy, double dz)
    {
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var off = Bearing.Off(fx, fy, fz, dx, dy, dz);
        var compass = CompassFacing(Bearing.Relative(fx, fz, dx, dz), dx, dy, dz);
        return Strength(off, distance, compass);
    }

    /// <summary>Pulses per second: faster the closer the target.</summary>
    public double PulseRate(double distance) => SlowestPulse + (FastestPulse - SlowestPulse) * Closeness(distance);

    /// <summary>Once shown, the arrow stays until this many blocks beyond <see cref="ArrowRange"/>, so it does not flicker at
    /// the edge.</summary>
    public const double ArrowRangeSlack = 2;

    /// <summary>Whether the arrow that points to the target is shown; <paramref name="shown"/>: whether it is now.</summary>
    public bool ShowsArrow(double distance, bool shown = false) => distance <= ArrowRange + (shown ? ArrowRangeSlack : 0);

    /// <summary>How close it is, in words: "faint", "weak", "moderate", "strong", "very strong", "intense".</summary>
    public string Band(double distance)
    {
        if (distance > FarDistance) return "faint";
        if (distance > 150) return "weak";
        if (distance > CloseRange) return "moderate";
        if (distance > 25) return "strong";
        if (distance > 10) return "very strong";
        return "intense";
    }

    /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> as a needle would: about 63% of the way in
    /// <paramref name="timeConstant"/> seconds.</summary>
    public static double Smooth(double current, double target, double seconds, double timeConstant = 0.15)
    {
        if (seconds <= 0) return current;
        var k = 1 - Math.Exp(-seconds / Math.Max(1e-3, timeConstant));
        return current + (target - current) * k;
    }
}
