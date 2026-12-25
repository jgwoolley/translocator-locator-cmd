#nullable enable

using System;
using System.Collections.Generic;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>Picks who should see a place on the map: an optional name for it, a button for everyone, and one per player online.
/// Picking closes the window.</summary>
public class GuiDialogShareLocation(
    ICoreClientAPI capi,
    string place,
    string name,
    Func<IReadOnlyList<IPlayer>> getPlayers,
    Action<IPlayer?, string> onPick) : GuiDialog(capi)
{
    private const int PlayersPerPage = 8;
    private const double Width = 340;
    private const double ButtonHeight = 26;
    private const string NameKey = "name";

    private string name = name;
    private int page;

    public override string? ToggleKeyCombinationCode => null;

    /// <summary>Above the world map, like the game's add-waypoint dialog.</summary>
    public override double DrawOrder => 0.2;

    public override bool PrefersUngrabbedMouse => true;

    public override void OnGuiOpened()
    {
        Compose();
    }

    private void Compose()
    {
        var dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
        var bgBounds = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        bgBounds.BothSizing = ElementSizing.FitToChildren;
        var contentBounds = ElementBounds.Fixed(0, GuiStyle.TitleBarHeight, Width, 0);
        contentBounds.verticalSizing = ElementSizing.FitToChildren;

        var label = CairoFont.WhiteSmallText();
        var composer = capi.Gui.CreateCompo("nf3ttlnavsharelocation", dialogBounds)
            .AddShadedDialogBG(bgBounds)
            .AddDialogTitleBar("Show a location", () => TryClose())
            .BeginChildElements(bgBounds)
            .BeginChildElements(contentBounds)
            .AddStaticText(place, label, ElementBounds.Fixed(0, 0, Width, 22))
            .AddStaticText("Name (optional):", label, ElementBounds.Fixed(0, 33, 130, 22))
            .AddTextInput(ElementBounds.Fixed(135, 28, Width - 135, 30), text => name = text, CairoFont.TextInput(), NameKey)
            .AddStaticText("Who should see it?", label, ElementBounds.Fixed(0, 72, Width, 22));

        var players = getPlayers();
        var y = 98.0;
        if (players.Count == 0)
        {
            composer.AddStaticText("Nobody else is online.", label, ElementBounds.Fixed(0, y, Width, 22));
        }
        else
        {
            composer.AddSmallButton("Everyone", () => OnPick(null), ElementBounds.Fixed(0, y, Width, ButtonHeight));
            y += ButtonHeight + 14;

            var pages = (players.Count + PlayersPerPage - 1) / PlayersPerPage;
            page = Math.Clamp(page, 0, pages - 1);
            for (var i = page * PlayersPerPage; i < Math.Min(players.Count, (page + 1) * PlayersPerPage); i++)
            {
                var player = players[i];
                composer.AddSmallButton(ShareText.Clean(player.PlayerName), () => OnPick(player),
                    ElementBounds.Fixed(0, y, Width, ButtonHeight));
                y += ButtonHeight + 6;
            }

            if (pages > 1)
            {
                y += 6;
                if (page > 0)
                    composer.AddSmallButton("<", () => ChangePage(-1), ElementBounds.Fixed(Width / 2 - 95, y, 30, 25));
                composer.AddStaticText($"Page {page + 1} of {pages}", label, ElementBounds.Fixed(Width / 2 - 55, y + 3, 110, 20));
                if (page < pages - 1)
                    composer.AddSmallButton(">", () => ChangePage(1), ElementBounds.Fixed(Width / 2 + 65, y, 30, 25));
            }
        }

        SingleComposer = composer.EndChildElements().EndChildElements().Compose();
        SingleComposer.GetTextInput(NameKey).SetValue(name);
    }

    private bool OnPick(IPlayer? player)
    {
        TryClose();
        onPick(player, name);
        return true;
    }

    private bool ChangePage(int delta)
    {
        page += delta;
        Compose();
        return true;
    }

    // Clicks in this window are not for the map behind it.
    public override void OnMouseDown(MouseEvent args)
    {
        base.OnMouseDown(args);
        if (SingleComposer.Bounds.PointInside(args.X, args.Y)) args.Handled = true;
    }

    public override void OnMouseUp(MouseEvent args)
    {
        base.OnMouseUp(args);
        if (SingleComposer.Bounds.PointInside(args.X, args.Y)) args.Handled = true;
    }
}
