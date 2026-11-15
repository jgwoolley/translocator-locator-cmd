using Vintagestory.API.Common;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>The lantern's rules that need no running game: its charge, and which structures and blocks are broken translocators.</summary>
public static class FinderRules
{
    /// <summary>Stack (and block entity) attribute with the charge, 0 (empty) to 1 (one temporal gear).</summary>
    public const string ChargeAttribute = "charge";

    public static float GetCharge(ItemStack? stack) =>
        stack?.Attributes == null ? 0 : Math.Clamp(stack.Attributes.GetFloat(ChargeAttribute), 0, 1);

    public static void SetCharge(ItemStack stack, float charge) =>
        stack.Attributes.SetFloat(ChargeAttribute, Math.Clamp(charge, 0, 1));

    /// <summary>The charge after <paramref name="seconds"/> of searching.</summary>
    public static float Drain(float charge, double seconds, double secondsPerGear) =>
        (float)Math.Max(0, charge - seconds / Math.Max(1, secondsPerGear));

    /// <summary>The charge one temporal gear gives: full, whatever was left.</summary>
    public const float FullCharge = 1;

    /// <summary>Full enough that another gear would be wasted.</summary>
    public static bool IsFull(float charge) => charge >= 0.99f;

    /// <summary>"72%".</summary>
    public static string Percent(float charge) => $"{Math.Round(Math.Clamp(charge, 0, 1) * 100):0}%";

    /// <summary>The structure part of a generated structure's code: <c>gates-1.json/gates</c> is <c>gates</c>.</summary>
    public static string StructureKind(string? code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        var slash = code.LastIndexOf('/');
        return slash >= 0 ? code[(slash + 1)..] : code;
    }

    public static bool IsTranslocatorStructure(string? code, IEnumerable<string> kinds)
    {
        var kind = StructureKind(code);
        return kind.Length > 0 && kinds.Any(k => string.Equals(k, kind, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A static translocator that still needs repairing (vanilla: <c>statictranslocator-broken-*</c>). Repaired ones
    /// (<c>-normal-</c>) and the unrepairable ones of story locations do not count.</summary>
    public static bool IsBrokenTranslocator(AssetLocation? code) =>
        code != null && code.Path.StartsWith("statictranslocator-broken", StringComparison.Ordinal);
}
