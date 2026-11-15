namespace Nf3t.VintageStory.Common;

/// <summary>How far and which way a place is, in words, for the route bar: the distance split into sideways and up/down, so a
/// translocator right under the player reads "28 m down", not "28 m E".</summary>
public static class Directions
{
    /// <summary>Sideways distances under this (blocks) are not mentioned when the place is above or below.</summary>
    public const double SidewaysMin = 2;

    /// <summary>Height differences under this (blocks) are not mentioned.</summary>
    public const double VerticalMin = 3;

    /// <summary>"30 m E", "6 m E and 25 m down", "28 m down" or "here", from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static string Describe(SimplePos to, SimplePos from)
    {
        double dx = to.X - from.X, dz = to.Z - from.Z;
        var sideways = Math.Sqrt(dx * dx + dz * dz);
        var dy = to.Y - from.Y;
        var vertical = Math.Abs(dy) >= VerticalMin ? $"{Math.Abs(dy)} m {(dy < 0 ? "down" : "up")}" : null;

        if (vertical == null) return sideways < 1 ? "here" : $"{(int)sideways} m {to.GetCompassDirection(from)}";
        if (sideways < SidewaysMin) return vertical;
        return $"{(int)sideways} m {to.GetCompassDirection(from)} and {vertical}";
    }

    /// <summary><see cref="Describe"/> as an instruction: "Walk 30 m E", "Walk 6 m E and 25 m down", "Go 28 m down".</summary>
    public static string Instruction(SimplePos to, SimplePos from)
    {
        var what = Describe(to, from);
        return (what.EndsWith(" m down") || what.EndsWith(" m up")) && !what.Contains(" and ") ? $"Go {what}" : $"Walk {what}";
    }
}
