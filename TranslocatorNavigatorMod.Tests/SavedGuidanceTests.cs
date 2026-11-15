using Newtonsoft.Json;
using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>Guidance kept across game restarts (<see cref="SaveData.GuidancePerSavegame"/>).</summary>
public class SavedGuidanceTests
{
    private static readonly SavedGuidance ToLake = new(new SimplePos(1000, 70, -2000), "Lake house");
    private static readonly SavedGuidance ToMine = new(new SimplePos(-500, 40, 300), null);

    [Fact]
    public void ItSurvivesSavingAndLoading()
    {
        var data = new SaveData();
        data.GuidancePerSavegame["world-a"] = ToLake;
        var json = JsonConvert.SerializeObject(data.Save());

        var loaded = new SaveData();
        loaded.Load(JsonConvert.DeserializeObject<SerializedSaveData>(json)!);
        Assert.Equal(ToLake, loaded.GuidancePerSavegame["world-a"]);
    }

    [Fact]
    public void AFileWithoutItStillLoads()
    {
        var loaded = new SaveData();
        loaded.Load(JsonConvert.DeserializeObject<SerializedSaveData>("{\"TranslocatorsPerSavegame\":{}}")!);
        Assert.Empty(loaded.GuidancePerSavegame);
    }

    [Fact]
    public void TheWorldThisGameChangedKeepsItsOwnValue()
    {
        // This game stopped guidance in world-a; the file still has the old destination: stopping must stick.
        var disk = new SaveData();
        disk.GuidancePerSavegame["world-a"] = ToLake;
        var memory = new SaveData();
        memory.Merge(disk.Save(), keepMemoryPaths: false, keepGuidanceFor: "world-a");
        Assert.False(memory.GuidancePerSavegame.ContainsKey("world-a"));
    }

    [Fact]
    public void OtherWorldsTakeWhatIsOnDisk()
    {
        // Another game instance started guidance in world-b and stopped it in world-c.
        var disk = new SaveData();
        disk.GuidancePerSavegame["world-b"] = ToMine;
        var memory = new SaveData();
        memory.GuidancePerSavegame["world-a"] = ToLake;
        memory.GuidancePerSavegame["world-c"] = ToMine;
        memory.Merge(disk.Save(), keepMemoryPaths: false, keepGuidanceFor: "world-a");

        Assert.Equal(ToLake, memory.GuidancePerSavegame["world-a"]);
        Assert.Equal(ToMine, memory.GuidancePerSavegame["world-b"]);
        Assert.False(memory.GuidancePerSavegame.ContainsKey("world-c"));
    }
}
