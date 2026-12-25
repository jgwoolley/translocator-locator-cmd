using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>Names from other players in chat, and links to places (<see cref="ShareText"/>).</summary>
public class ShareTextTests
{
    private static readonly SimplePos Spawn = new(500000, 110, 500000), Mine = new(500120, 72, 499955);

    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData(" Old mine ", "Old mine")]
    [InlineData("<a href=\"x\">click</a>", "a href=xclick/a")]
    [InlineData("a\nb&lt;", "ablt;")]
    public void MarkupIsRemoved(string? text, string expected)
    {
        Assert.Equal(expected, ShareText.Clean(text));
    }

    [Fact]
    public void LongNamesAreCut()
    {
        Assert.Equal(ShareText.MaxNameLength, ShareText.Clean(new string('x', 500)).Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Old mine, level 2")]
    [InlineData("100% / = ü")]
    public void APlaceLinkCanBeReadBack(string name)
    {
        var href = ShareText.PlaceLink("panmap", Mine, name);
        Assert.True(ShareText.TryParsePlaceLink(href, "panmap", out var pos, out var read));
        Assert.Equal(Mine, pos);
        Assert.Equal(name, read);
        Assert.False(ShareText.TryParsePlaceLink(href, "panmapshare", out _, out _));
    }

    [Theory]
    [InlineData("panmap://")]
    [InlineData("panmap://1,2")]
    [InlineData("panmap://1,x,3")]
    [InlineData("panmap://1,2,99999999999")]
    public void BrokenLinksAreRefused(string href)
    {
        Assert.False(ShareText.TryParsePlaceLink(href, "panmap", out _, out _));
    }

    [Fact]
    public void ThePlainLinkIsTheGamesOwnFormat()
    {
        Assert.Equal("<strong>Ann</strong> wants to show you a location: [120, 72, -45] Old=mine. " +
                     "<a href=\"worldmap://=500120=72=499955=Old mine\">Show on map</a> (adds a waypoint)",
            ShareText.WorldMapMessage("Ann", Mine, "Old=mine", Spawn));
        Assert.Contains("=Shown by Ann\">", ShareText.WorldMapMessage("Ann", Mine, "", Spawn));
    }
}
