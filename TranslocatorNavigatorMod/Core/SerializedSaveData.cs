using Newtonsoft.Json;

namespace Nf3t.VintageStory.Common;

public class SerializedSaveData
{
    [JsonProperty] public Dictionary<string, List<TranslocatorEntry>> TranslocatorsPerSavegame { get; } = new();

    [JsonProperty] public Dictionary<string, SimplePos> DefaultSpawnPositionPerSavegame { get; } = new();

    [JsonProperty] public Dictionary<string, TranslocatorPath> LastTranslocatorPathPerSavegame { get; } = new();

    /// <summary>The destination being guided to, per world (none when not guiding).</summary>
    [JsonProperty] public Dictionary<string, SavedGuidance> GuidancePerSavegame { get; } = new();

    // Translocator Locator 2.x also stored the map waypoints it added under "WayPointsPerSavegame". Unknown keys are
    // ignored when reading, so old files still load; the key is dropped on the next save.
}