#nullable enable

using System;
using System.Collections.Generic;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// A list of places (e.g. Translocator Locator's search results), each with a button to route there. Each row is one line
/// (name, coordinates, distance and direction), plus a smaller second line for the place's detail when it has one; a line too
/// long for the window ends in "…", and hovering the row shows it all.
/// </summary>
public class GuiDialogLocations(ICoreClientAPI capi, Navigator navigator, Action<NavigatorLocation> onRoute)
    : GuiDialog(capi)
{
    private const int RowsPerPage = 10;
    private const double Width = 560;
    private const double TextWidth = Width - 140;
    private const double RowHeight = 30, DetailHeight = 16;

    private string title = "Locations";
    private IReadOnlyList<NavigatorLocation> locations = [];
    private int page;

    public override string? ToggleKeyCombinationCode => null;

    public void Show(string newTitle, IReadOnlyList<NavigatorLocation> newLocations)
    {
        title = newTitle;
        locations = newLocations;
        page = 0;
        if (IsOpened()) Compose();
        else TryOpen();
    }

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
        var detailFont = CairoFont.WhiteDetailText().WithColor([0.78, 0.74, 0.66, 1]);
        var composer = capi.Gui.CreateCompo("nf3ttlnavlocations", dialogBounds)
            .AddShadedDialogBG(bgBounds)
            .AddDialogTitleBar($"{title} ({locations.Count})", () => TryClose())
            .BeginChildElements(bgBounds)
            .BeginChildElements(contentBounds);

        var player = navigator.Context.GetPlayerPos();
        if (locations.Count == 0)
            composer.AddStaticText("Nothing found.", label, ElementBounds.Fixed(0, 4, Width, 22));

        var pages = Math.Max(1, (int)Math.Ceiling(locations.Count / (double)RowsPerPage));
        page = Math.Clamp(page, 0, pages - 1);
        var y = 0.0;
        for (var i = page * RowsPerPage; i < Math.Min(locations.Count, (page + 1) * RowsPerPage); i++)
        {
            var location = locations[i];
            var text = $"{location.Name}: {navigator.Coords(location.Pos)} " +
                       $"({(int)location.Pos.DistanceTo(player)} m {location.Pos.GetCompassDirection(player)})";
            var hasDetail = !string.IsNullOrEmpty(location.Detail);
            var rowHeight = RowHeight + (hasDetail ? DetailHeight : 0);

            composer.AddStaticText(Fit(text, label, TextWidth), label, ElementBounds.Fixed(0, y + 4, TextWidth, 22));
            if (hasDetail)
                composer.AddStaticText(Fit(location.Detail!, detailFont, TextWidth), detailFont,
                    ElementBounds.Fixed(0, y + 26, TextWidth, DetailHeight));
            composer.AddHoverText(hasDetail ? $"{text}\n{location.Detail}" : text, label, 450,
                ElementBounds.Fixed(0, y, TextWidth, rowHeight - 4));
            composer.AddSmallButton("Route", () =>
            {
                onRoute(location);
                return true;
            }, ElementBounds.Fixed(Width - 130, y, 64, 26));
            var coords = navigator.Coords(location.Pos);
            composer.AddSmallButton("Copy", () => OnCopy(coords), ElementBounds.Fixed(Width - 60, y, 60, 26));
            y += rowHeight;
        }

        if (pages > 1)
        {
            var pagingY = y + 10;
            var middle = Width / 2;
            if (page > 0)
                composer.AddSmallButton("<", () => ChangePage(-1), ElementBounds.Fixed(middle - 95, pagingY, 30, 25));
            composer.AddStaticText($"Page {page + 1} of {pages}", label,
                ElementBounds.Fixed(middle - 55, pagingY + 3, 110, 20));
            if (page < pages - 1)
                composer.AddSmallButton(">", () => ChangePage(1), ElementBounds.Fixed(middle + 65, pagingY, 30, 25));
        }

        SingleComposer = composer.EndChildElements().EndChildElements().Compose();
    }

    /// <summary><paramref name="text"/> cut short with "…" so that it fits <paramref name="width"/> (unscaled) on one line.</summary>
    private static string Fit(string text, CairoFont font, double width)
    {
        var max = GuiElement.scaled(width);
        if (font.GetTextExtents(text).Width <= max) return text;
        int low = 0, high = text.Length;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (font.GetTextExtents(text[..mid].TrimEnd() + "…").Width <= max) low = mid;
            else high = mid - 1;
        }
        return text[..low].TrimEnd() + "…";
    }

    private bool OnCopy(string text)
    {
        capi.Forms.SetClipboardText(text);
        capi.ShowChatMessage($"[Translocator Navigator] Copied {text} to the clipboard.");
        return true;
    }

    private bool ChangePage(int delta)
    {
        page += delta;
        Compose();
        return true;
    }
}
