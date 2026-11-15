using Nf3t.VintageStory.TranslocatorLocator;
using Vintagestory.API.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorLocator.Tests;

/// <summary>The lantern's charge and how it recognises translocator structures and blocks (<see cref="FinderRules"/>).</summary>
public class FinderRulesTests
{
    [Fact]
    public void AnHourOfSearchingUsesUpOneGear()
    {
        var charge = FinderRules.FullCharge;
        for (var second = 0; second < 1800; second++) charge = FinderRules.Drain(charge, 1, 3600);
        Assert.Equal(0.5f, charge, 3);
        Assert.Equal(0f, FinderRules.Drain(charge, 4000, 3600));
    }

    [Fact]
    public void ANonsenseDurationDoesNotDivideByZero()
    {
        Assert.Equal(0f, FinderRules.Drain(1, 5, 0));
    }

    [Theory]
    [InlineData(1.0f, true)]
    [InlineData(0.995f, true)]
    [InlineData(0.9f, false)]
    [InlineData(0f, false)]
    public void OnlyAFullLanternRefusesAGear(float charge, bool full)
    {
        Assert.Equal(full, FinderRules.IsFull(charge));
    }

    [Theory]
    [InlineData(0f, "0%")]
    [InlineData(0.724f, "72%")]
    [InlineData(1f, "100%")]
    [InlineData(1.5f, "100%")]
    public void ChargeReadsAsAPercentage(float charge, string text)
    {
        Assert.Equal(text, FinderRules.Percent(charge));
    }

    [Theory]
    [InlineData("gates-1.json/gates", "gates")]
    [InlineData("game:gates-3.json/gates", "gates")]
    [InlineData("gates", "gates")]
    [InlineData("s-kitchen1.json/undergroundruin", "undergroundruin")]
    [InlineData(null, "")]
    public void TheStructureKindIsTheCodeAfterTheLastSlash(string? code, string kind)
    {
        Assert.Equal(kind, FinderRules.StructureKind(code));
    }

    [Fact]
    public void GatesHoldTranslocators()
    {
        string[] kinds = ["gates"];
        Assert.True(FinderRules.IsTranslocatorStructure("gates-2.json/gates", kinds));
        Assert.True(FinderRules.IsTranslocatorStructure("gates-2.json/GATES", kinds));
        Assert.False(FinderRules.IsTranslocatorStructure("s-kitchen1.json/undergroundruin", kinds));
        Assert.False(FinderRules.IsTranslocatorStructure("", kinds));
    }

    [Theory]
    [InlineData("game:statictranslocator-broken-north", true)]
    [InlineData("game:statictranslocator-normal-north", false)]
    [InlineData("game:statictranslocator-unrepairable-east", false)]
    [InlineData("game:rock-granite", false)]
    public void OnlyBrokenTranslocatorsAreSensed(string code, bool broken)
    {
        Assert.Equal(broken, FinderRules.IsBrokenTranslocator(new AssetLocation(code)));
    }
}
