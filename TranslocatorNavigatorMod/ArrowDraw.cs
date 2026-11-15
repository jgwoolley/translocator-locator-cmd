#nullable enable

using System;
using Cairo;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>The direction arrow of the route bar (<see cref="HudNavigator"/>) and the signal display (<see cref="HudSignal"/>).</summary>
public static class ArrowDraw
{
    /// <summary>Redraw an arrow only when it turns by more than this (radians, about 3 degrees).</summary>
    public const double RedrawStep = 0.05;

    /// <summary>Whether an arrow showing <paramref name="drawn"/> needs redrawing to show <paramref name="next"/>.</summary>
    public static bool NeedsRedraw(Pointer drawn, Pointer next)
    {
        if (drawn.Kind != next.Kind) return true;
        if (!next.HasTurn) return false;
        return Math.Abs(Math.IEEERemainder(next.Angle - drawn.Angle, 2 * Math.PI)) >= RedrawStep;
    }

    /// <summary>
    /// Where a dynamic custom draw element's top left corner is on <paramref name="surface"/>. Such an element paints into a
    /// surface of its own, the size of the element, so that is (0, 0); drawX/drawY (the element's place in the whole dialog)
    /// would land outside it. They are used only if the game ever hands over the dialog's shared surface instead.
    /// </summary>
    public static (double X, double Y) Origin(ImageSurface surface, ElementBounds bounds)
    {
        var own = surface.Width <= Math.Ceiling(bounds.InnerWidth) + 1;
        return own ? (0, 0) : (bounds.drawX, bounds.drawY);
    }

    /// <summary>
    /// Draws <paramref name="pointer"/>, filling the element: for a turn, a white arrow turned that far clockwise from straight up
    /// (up is straight ahead); for a target steeply below or above, a gold arrow pointing down onto a floor line or up to a
    /// ceiling line (so it can't be mistaken for "behind you"); for one steeply below/above and off to the side, a gold turn
    /// arrow with a small down/up triangle in its corner; nothing for <see cref="PointerKind.None"/>.
    /// </summary>
    public static void Draw(Cairo.Context ctx, ImageSurface surface, ElementBounds bounds, Pointer pointer, double alpha = 0.95)
    {
        if (pointer.Kind == PointerKind.None) return;

        var r = bounds.InnerWidth / 2 * 0.9;
        var (x0, y0) = Origin(surface, bounds);
        var cx = x0 + bounds.InnerWidth / 2;
        var cy = y0 + bounds.InnerHeight / 2;
        ctx.Save();
        ctx.Translate(cx, cy);

        if (pointer.HasTurn)
        {
            var steep = pointer.Kind != PointerKind.Turn;
            if (steep)
            {
                // The small down (or up) triangle, not turned, in the bottom (top) right corner.
                var below = pointer.Kind == PointerKind.BelowTurn;
                var t = r * 0.38;
                var sign = below ? 1 : -1;
                double tx = r * 0.72, ty = sign * r * 0.62;
                ctx.MoveTo(tx - t, ty - sign * t * 0.6);
                ctx.LineTo(tx + t, ty - sign * t * 0.6);
                ctx.LineTo(tx, ty + sign * t * 0.8);
                ctx.ClosePath();
                ctx.SetSourceRGBA(1, 0.83, 0.3, alpha);
                ctx.FillPreserve();
                ctx.SetSourceRGBA(0, 0, 0, 0.6 * alpha);
                ctx.LineWidth = 1.5;
                ctx.Stroke();
            }

            var a = steep ? 0.85 : 1;
            ctx.Rotate(pointer.Angle); // Cairo's y points down, so a positive angle turns clockwise, like the bearing.
            ctx.MoveTo(0, -r * a);
            ctx.LineTo(r * 0.7 * a, r * 0.6 * a);
            ctx.LineTo(0, r * 0.25 * a);
            ctx.LineTo(-r * 0.7 * a, r * 0.6 * a);
            ctx.ClosePath();
            if (steep) ctx.SetSourceRGBA(1, 0.83, 0.3, alpha);
            else ctx.SetSourceRGBA(1, 1, 1, alpha);
        }
        else
        {
            // Drawn pointing down; flipped for above. A short shaft, a head, and the floor line it points at.
            if (pointer.Kind == PointerKind.Above) ctx.Scale(1, -1);
            var w = r * 0.28;
            ctx.MoveTo(-w, -r);
            ctx.LineTo(w, -r);
            ctx.LineTo(w, r * 0.05);
            ctx.LineTo(r * 0.65, r * 0.05);
            ctx.LineTo(0, r * 0.62);
            ctx.LineTo(-r * 0.65, r * 0.05);
            ctx.LineTo(-w, r * 0.05);
            ctx.ClosePath();
            ctx.Rectangle(-r * 0.8, r * 0.78, r * 1.6, r * 0.2);
            ctx.SetSourceRGBA(1, 0.83, 0.3, alpha);
        }

        ctx.FillPreserve();
        ctx.SetSourceRGBA(0, 0, 0, 0.6 * alpha);
        ctx.LineWidth = 1.5;
        ctx.Stroke();
        ctx.Restore();
    }
}
