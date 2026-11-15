#nullable enable

using System;
using Cairo;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>Something to sense with the signal display: where it is, what to call it, and how the signal behaves.</summary>
public sealed record SignalTarget(double X, double Y, double Z, string Label, SignalShape Shape);

/// <summary>
/// A hot/cold display for a target whose position is not shown (e.g. Resonance Lantern's broken translocator): a meter above the
/// hotbar that peaks when the player aims at the target (higher the closer it is, full on arrival), rings around the crosshair
/// that pulse faster the closer it is, and, only in the last few blocks, an arrow (or a below/above marker, see
/// <see cref="Pointer"/>). No coordinates or distances, only words ("faint" to "intense"). Separate from the route bar
/// (<see cref="HudNavigator"/>), so a route and a signal can be shown at once.
/// </summary>
public class HudSignal : HudElement
{
    private const double MeterWidth = 300;
    private const double BarHeight = 9;
    private const double ArrowSize = 28;
    private const double RingsSize = 200;

    /// <summary>Above the hotbar and the health and hunger bars.</summary>
    private const double BottomOffset = -150;

    /// <summary>The rings are redrawn at most this often (milliseconds), the meter when it moves by 1%.</summary>
    private const long RingRedrawMs = 33;

    private SignalTarget? target;
    private double strength;
    private double drawnStrength = -1;
    private double phase;
    private Pointer arrow = Pointer.None;
    private string text = "";
    private long lastRingRedraw;

    public HudSignal(ICoreClientAPI capi) : base(capi)
    {
        var meterBounds = ElementStdBounds.AutosizedMainDialog
            .WithAlignment(EnumDialogArea.CenterBottom)
            .WithFixedAlignmentOffset(ArrowSize / 2 + 4, BottomOffset);
        var bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding / 2);
        bgBounds.BothSizing = ElementSizing.FitToChildren;
        Composers["meter"] = capi.Gui.CreateCompo("nf3tsignalmeter", meterBounds)
            .AddShadedDialogBG(bgBounds, false)
            .BeginChildElements(bgBounds)
            .AddDynamicText("", CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Center),
                ElementBounds.Fixed(0, 0, MeterWidth, 22), "text")
            .AddDynamicCustomDraw(ElementBounds.Fixed(0, 25, MeterWidth, BarHeight), DrawBar, "bar")
            .AddDynamicCustomDraw(ElementBounds.Fixed(MeterWidth + 8, 3, ArrowSize, ArrowSize), DrawArrow, "arrow")
            .EndChildElements()
            .Compose();

        var ringBounds = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, 0, 0, RingsSize, RingsSize);
        Composers["rings"] = capi.Gui.CreateCompo("nf3tsignalrings", ringBounds)
            .AddDynamicCustomDraw(ElementBounds.Fixed(0, 0, RingsSize, RingsSize), DrawRings, "rings")
            .Compose();
    }

    public override string? ToggleKeyCombinationCode => null;
    public override bool Focusable => false;

    /// <summary>Display only: never takes the mouse (the rings sit over the crosshair, where a grabbed mouse always is, so taking clicks would stop the player placing and breaking blocks).</summary>
    public override bool ShouldReceiveMouseEvents() => false;

    /// <summary>The target being sensed, or null.</summary>
    public SignalTarget? Target => target;

    /// <summary>Starts sensing <paramref name="newTarget"/> (or moves to it, keeping the needle where it is).</summary>
    public void Show(SignalTarget newTarget)
    {
        target = newTarget;
        if (!IsOpened()) TryOpen();
    }

    public void Clear()
    {
        target = null;
        strength = 0;
        drawnStrength = -1;
        arrow = Pointer.None;
        text = "";
        if (IsOpened()) TryClose();
    }

    public override void OnRenderGUI(float deltaTime)
    {
        if (target != null) Update(target, deltaTime);
        base.OnRenderGUI(deltaTime);
    }

    private void Update(SignalTarget t, float deltaTime)
    {
        var entity = capi.World.Player?.Entity;
        if (entity == null) return;

        var pos = entity.Pos;
        double dx = t.X + 0.5 - pos.X, dy = t.Y + 0.5 - pos.Y, dz = t.Z + 0.5 - pos.Z;
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var view = pos.GetViewVector();

        strength = SignalShape.Smooth(strength, t.Shape.StrengthFor(view.X, view.Y, view.Z, dx, dy, dz), deltaTime);
        phase = (phase + deltaTime * t.Shape.PulseRate(distance)) % 1;

        var next = $"{t.Label} · {t.Shape.Band(distance)}";
        if (next != text)
        {
            text = next;
            Composers["meter"].GetDynamicText("text").SetNewText(text);
        }

        if (Math.Abs(strength - drawnStrength) >= 0.01)
        {
            drawnStrength = strength;
            Composers["meter"].GetCustomDraw("bar").Redraw();
        }

        var pointer = t.Shape.ShowsArrow(distance, arrow.Kind != PointerKind.None) ? Pointer.For(view.X, view.Z, dx, dy, dz, arrow) : Pointer.None;
        if (ArrowDraw.NeedsRedraw(arrow, pointer))
        {
            arrow = pointer;
            Composers["meter"].GetCustomDraw("arrow").Redraw();
        }

        var now = capi.ElapsedMilliseconds;
        if (now - lastRingRedraw >= RingRedrawMs)
        {
            lastRingRedraw = now;
            Composers["rings"].GetCustomDraw("rings").Redraw();
        }
    }

    private void DrawBar(Cairo.Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        var (x, y) = ArrowDraw.Origin(surface, bounds);
        double w = bounds.InnerWidth, h = bounds.InnerHeight;

        ctx.SetSourceRGBA(0, 0, 0, 0.5);
        ctx.Rectangle(x, y, w, h);
        ctx.Fill();

        var fill = Math.Clamp(drawnStrength, 0, 1) * w;
        if (fill > 0.5)
        {
            using var gradient = new LinearGradient(x, 0, x + w, 0);
            gradient.AddColorStop(0, new Color(0.23, 0.6, 0.45, 1));
            gradient.AddColorStop(0.6, new Color(0.6, 1, 0.4, 1));
            gradient.AddColorStop(1, new Color(1, 0.83, 0.3, 1));
            ctx.SetSource(gradient);
            ctx.Rectangle(x, y, fill, h);
            ctx.Fill();
        }

        ctx.SetSourceRGBA(1, 1, 1, 0.25);
        ctx.LineWidth = 1;
        ctx.Rectangle(x + 0.5, y + 0.5, w - 1, h - 1);
        ctx.Stroke();
    }

    private void DrawArrow(Cairo.Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        ArrowDraw.Draw(ctx, surface, bounds, arrow);
    }

    /// <summary>Three rings that grow out from the crosshair and fade, as bright as the meter is full.</summary>
    private void DrawRings(Cairo.Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        if (target == null || strength < 0.02) return;
        var (x, y) = ArrowDraw.Origin(surface, bounds);
        var cx = x + bounds.InnerWidth / 2;
        var cy = y + bounds.InnerHeight / 2;
        var inner = bounds.InnerWidth * 0.08;
        var outer = bounds.InnerWidth / 2 - 2;

        ctx.LineWidth = 2;
        for (var i = 0; i < 3; i++)
        {
            var p = (phase + i / 3.0) % 1;
            var alpha = strength * (1 - p) * 0.85;
            if (alpha < 0.02) continue;
            ctx.SetSourceRGBA(0.5, 0.88, 0.81, alpha);
            ctx.Arc(cx, cy, inner + p * (outer - inner), 0, 2 * Math.PI);
            ctx.Stroke();
        }
    }
}
