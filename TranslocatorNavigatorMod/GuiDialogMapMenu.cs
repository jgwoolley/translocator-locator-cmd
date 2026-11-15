#nullable enable

using System;
using System.Collections.Generic;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// A small menu at the mouse, opened by right-clicking the world map (see <see cref="TranslocatorMapLayer"/>): a title line and a
/// button per entry. Picking an entry, pressing Escape or clicking anywhere outside it closes it.
/// </summary>
public class GuiDialogMapMenu : GuiDialog
{
    private const double Width = 220;
    private const double ButtonHeight = 26;

    public GuiDialogMapMenu(ICoreClientAPI capi, string title, IReadOnlyList<(string Label, Action Act)> entries, double mouseX,
        double mouseY) : base(capi)
    {
        // Fixed positions are in unscaled GUI units; the mouse is in screen pixels.
        var scale = GuiElement.scaled(1);
        var dialogBounds = ElementBounds.FixedPos(EnumDialogArea.None, mouseX / scale + 4, mouseY / scale + 4)
            .WithSizing(ElementSizing.FitToChildren);
        var bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding / 2);
        bgBounds.BothSizing = ElementSizing.FitToChildren;

        var composer = capi.Gui.CreateCompo("nf3ttlnavmapmenu", dialogBounds)
            .AddShadedDialogBG(bgBounds, false)
            .BeginChildElements(bgBounds)
            .AddStaticText(title, CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 0, Width, 40));
        double y = 44;
        foreach (var (label, act) in entries)
        {
            composer.AddSmallButton(label, () =>
            {
                TryClose();
                act();
                return true;
            }, ElementBounds.Fixed(0, y, Width, ButtonHeight));
            y += ButtonHeight + 6;
        }
        SingleComposer = composer.EndChildElements().Compose();
    }

    public override string? ToggleKeyCombinationCode => null;

    /// <summary>Above the world map, like the game's add-waypoint dialog.</summary>
    public override double DrawOrder => 0.2;

    public override bool PrefersUngrabbedMouse => true;

    public override void OnMouseDown(MouseEvent args)
    {
        base.OnMouseDown(args);
        if (!SingleComposer.Bounds.PointInside(args.X, args.Y)) TryClose();
    }
}
