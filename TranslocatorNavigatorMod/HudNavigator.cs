#nullable enable

using System;
using Cairo;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// A bar near the top of the screen with the next step of the route being followed, and an arrow on its right that
/// points to where the step leads relative to where the player looks (up is straight ahead), or shows that it is steeply
/// below or above (see <see cref="Pointer"/>). For a teleport step that is the translocator to step into.
/// </summary>
public class HudNavigator : HudElement
{
    private const int ArrivedShownMs = 5000;

    /// <summary>Below the game's block info tooltip, which sits at the top of the screen.</summary>
    private const double TopOffset = 120;

    private const double TextWidth = 520;
    private const double ArrowSize = 32;

    private readonly Navigator navigator;
    private string text = "";
    private long arrivedCallback;

    /// <summary>What the arrow shows.</summary>
    private Pointer arrow = Pointer.None;

    public HudNavigator(ICoreClientAPI capi, Navigator navigator) : base(capi)
    {
        this.navigator = navigator;

        var dialogBounds = ElementStdBounds.AutosizedMainDialog
            .WithAlignment(EnumDialogArea.CenterTop)
            .WithFixedAlignmentOffset(0, TopOffset);
        var bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding / 2);
        bgBounds.BothSizing = ElementSizing.FitToChildren;

        SingleComposer = capi.Gui.CreateCompo("nf3ttlnavhud", dialogBounds)
            .AddShadedDialogBG(bgBounds, false)
            .BeginChildElements(bgBounds)
            .AddDynamicText("", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 0, TextWidth, 40), "text")
            .AddDynamicCustomDraw(ElementBounds.Fixed(TextWidth + 8, 2, ArrowSize, ArrowSize), DrawArrow, "arrow")
            .EndChildElements()
            .Compose();
    }

    public override string? ToggleKeyCombinationCode => null;
    public override bool Focusable => false;

    /// <summary>Display only: never takes the mouse (clicks go through to the world or the open inventory).</summary>
    public override bool ShouldReceiveMouseEvents() => false;

    /// <summary>Shows, updates or hides the HUD to match the navigator. Called on every tick while guiding.</summary>
    public void Refresh()
    {
        var guidance = navigator.Guidance;
        if (guidance == null)
        {
            CancelArrived();
            if (IsOpened()) TryClose();
            text = "";
            arrow = Pointer.None;
            return;
        }

        string next;
        var pointer = Pointer.None;
        var current = guidance.Current;
        if (current == null)
        {
            next = "Translocator Navigator: arrived.";
            if (arrivedCallback == 0)
                arrivedCallback = capi.Event.RegisterCallback(_ =>
                {
                    arrivedCallback = 0;
                    navigator.StopGuidance();
                }, ArrivedShownMs);
        }
        else
        {
            CancelArrived();
            var player = navigator.Context.GetPlayerPos();
            next = $"Step {guidance.Index + 1}/{guidance.Steps.Count}: " + navigator.DescribeLive(current.Value, player);
            pointer = PointerTo(current.Value.Kind == StepKind.Teleport ? current.Value.From : current.Value.To);
        }

        if (next != text)
        {
            text = next;
            SingleComposer.GetDynamicText("text").SetNewText(text);
        }

        UpdateArrow(pointer);

        if (!IsOpened()) TryOpen();
    }

    /// <summary>The arrow towards the middle of block <paramref name="target"/>, from the player's exact position.</summary>
    private Pointer PointerTo(SimplePos target)
    {
        var entity = capi.World.Player?.Entity;
        if (entity == null) return Pointer.None;
        var pos = entity.Pos;
        var view = pos.GetViewVector();
        return Pointer.For(view.X, view.Z, target.X + 0.5 - pos.X, target.Y + 0.5 - pos.Y, target.Z + 0.5 - pos.Z, arrow);
    }

    private void UpdateArrow(Pointer pointer)
    {
        if (!ArrowDraw.NeedsRedraw(arrow, pointer)) return;
        arrow = pointer;
        SingleComposer.GetCustomDraw("arrow").Redraw();
    }

    private void DrawArrow(Cairo.Context ctx, ImageSurface surface, ElementBounds bounds)
    {
        ArrowDraw.Draw(ctx, surface, bounds, arrow);
    }

    private void CancelArrived()
    {
        if (arrivedCallback == 0) return;
        capi.Event.UnregisterCallback(arrivedCallback);
        arrivedCallback = 0;
    }
}
