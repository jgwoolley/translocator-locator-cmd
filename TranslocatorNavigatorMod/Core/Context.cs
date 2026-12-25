using System.Collections;
using Newtonsoft.Json;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace Nf3t.VintageStory.Common;

public class Context
{
    public Context(ICoreClientAPI clientApi)
    {
        ClientApi = clientApi;
        SaveData = new SaveData();
        SaveFilePath = Path.Combine(GamePaths.DataPath, "ModData", "Nf3tData.json");
        IsDirty = false;
        DefaultSpawnPosition = new SimplePos(ClientApi.World.DefaultSpawnPosition.AsBlockPos.X,
            ClientApi.World.DefaultSpawnPosition.AsBlockPos.Y, ClientApi.World.DefaultSpawnPosition.AsBlockPos.Z);
        SaveData.DefaultSpawnPositionPerSavegame[ClientApi.World.SavegameIdentifier] = DefaultSpawnPosition;
        SaveData.TranslocatorsPerSavegame.TryGetValue(ClientApi.World.SavegameIdentifier, out var translocators);
        if (translocators == null)
        {
            translocators = new Dictionary<SimplePos, SimplePos?>();
            SaveData.TranslocatorsPerSavegame[ClientApi.World.SavegameIdentifier] = translocators;
        }

        Translocators = translocators;
    }

    public ICoreClientAPI ClientApi { get; }
    public SaveData SaveData { get; }
    private string SaveFilePath { get; }
    public bool IsDirty { get; set; }
    private bool PathsChanged { get; set; }
    private bool GuidanceChanged { get; set; }

    /// <summary>Where the player is being guided in this world, kept across game restarts; null when not guiding.</summary>
    public SavedGuidance? SavedGuidance
    {
        get => SaveData.GuidancePerSavegame.GetValueOrDefault(ClientApi.World.SavegameIdentifier);
        set
        {
            if (value == SavedGuidance) return;
            if (value == null) SaveData.GuidancePerSavegame.Remove(ClientApi.World.SavegameIdentifier);
            else SaveData.GuidancePerSavegame[ClientApi.World.SavegameIdentifier] = value;
            GuidanceChanged = true;
            IsDirty = true;
        }
    }

    private static readonly object SaveLock = new();
    public SimplePos DefaultSpawnPosition { get; }
    private Dictionary<SimplePos, SimplePos?> Translocators { get; }
    public IReadOnlyDictionary<SimplePos, SimplePos?> KnownTranslocators => Translocators;
    private TranslocatorPathResult? TranslocatorPathResult { get; set; }

    public void Load()
    {
        Load(SaveFilePath);
    }

    private void Load(string path)
    {
        var serializedSaveData = ReadFromDisk(path);
        if (serializedSaveData != null) SaveData.Load(serializedSaveData);
    }

    private SerializedSaveData? ReadFromDisk(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<SerializedSaveData>(json);
        }
        catch (Exception e)
        {
            ClientApi.Logger.Error(e);
            return null;
        }
    }

    public void Save()
    {
        if (!IsDirty) return;

        try
        {
            lock (SaveLock)
            {
                // Pick up anything written since we loaded (another game instance, or an older Translocator Locator that
                // still compiles its own copy of this class), so we don't overwrite it.
                var onDisk = ReadFromDisk(SaveFilePath);
                if (onDisk != null) SaveData.Merge(onDisk, PathsChanged, GuidanceChanged ? ClientApi.World.SavegameIdentifier : null);

                var directoryPath = Path.GetDirectoryName(SaveFilePath);
                if (directoryPath != null) Directory.CreateDirectory(directoryPath);
                var serializedSaveData = SaveData.Save();

                var json = JsonConvert.SerializeObject(serializedSaveData, Formatting.Indented);

                // Write-then-move so a crash can't leave a half-written file for the other mod to read.
                var tempPath = SaveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, SaveFilePath, true);

                IsDirty = false;
                PathsChanged = false;
                GuidanceChanged = false;
                var total = serializedSaveData.TranslocatorsPerSavegame.Values.Sum(dict => dict.Count);
                ClientApi.Logger.Debug($"[Translocator Navigator] {total} translocator(s) saved to disk.");
            }
        }
        catch (Exception e)
        {
            ClientApi.Logger.Error(e);
        }
    }

    public void AddTranslocator(SimplePos position, SimplePos? targetLocation)
    {
        if (!Translocators.TryGetValue(position, out var existing) || existing != targetLocation)
        {
            Translocators[position] = targetLocation;
            IsDirty = true; // Mark for saving later
            ClientApi.Logger.Debug("[Translocator Navigator] Recorded: {0} -> {1}", position,
                targetLocation?.ToString() ?? "Unknown");
        }
    }

    /// <summary>Adds the translocators another player shared. What this player knows already is kept, see
    /// <see cref="TranslocatorMerge"/>; positions outside the world are left out.</summary>
    /// <returns>How many were not known, and of how many known ones it is now known where they lead.</returns>
    public (int Added, int Linked) Import(IEnumerable<TranslocatorEntry> entries)
    {
        var blocks = ClientApi.World.BlockAccessor;
        var mapSize = new SimplePos(blocks.MapSizeX, blocks.MapSizeY, blocks.MapSizeZ);
        int added = 0, linked = 0;
        foreach (var entry in entries)
        {
            if (!TranslocatorMerge.IsInside(entry, mapSize)) continue;
            switch (TranslocatorMerge.Merge(Translocators, entry))
            {
                case MergeResult.Added: added++; break;
                case MergeResult.Linked: linked++; break;
            }
        }

        if (added + linked > 0) IsDirty = true;
        return (added, linked);
    }

    /// <param name="refresh">Recalculate even when the start and goal match the last path, e.g. to pick up
    /// translocators recorded since.</param>
    public TranslocatorPathResult CalculatePath(SimplePos startPos,
        SimplePos goalPos, bool refresh = false)
    {
        SaveData.LastTranslocatorPathPerSavegame.TryGetValue(ClientApi.World.SavegameIdentifier, out var existing);
        if (!refresh && TranslocatorPathResult != null && existing.StartPos == startPos && existing.GoalPos == goalPos)
            return TranslocatorPathResult;
        var result = new TranslocatorPathResult(Translocators, startPos, goalPos);
        SaveData.LastTranslocatorPathPerSavegame[ClientApi.World.SavegameIdentifier] =
            new TranslocatorPath(startPos, goalPos);
        PathsChanged = true;
        IsDirty = true;
        TranslocatorPathResult = result;
        return result;
    }

    private static SimplePos GetSimplePos(EntityPos pos)
    {
        return new SimplePos((int)pos.X, (int)pos.Y,
            (int)pos.Z);
    }

    public static SimplePos GetSimplePos(Vec3d pos)
    {
        return new SimplePos((int)pos.X, (int)pos.Y,
            (int)pos.Z);
    }

    public SimplePos GetPlayerPos()
    {
        return GetSimplePos(ClientApi.World.Player.Entity.Pos);
    }

    public TextCommandResult GetCollectionPerSaveCount<T>(string name, Dictionary<string, T> collection)
        where T : IEnumerable?
    {
        var worldId = ClientApi.World.SavegameIdentifier;

        // Log available keys for debugging
        var keys = string.Join(", ", collection.Keys);
        ClientApi.Logger.Debug("Current World: {0}. Available worlds: [{1}].", worldId, keys);

        // 1. Calculate Local Count (Safe check for missing key or null value)
        var localCount = 0;
        if (collection.TryGetValue(worldId, out var value) && value != null) localCount = value.Cast<object>().Count();

        // 2. Calculate Global Count
        // We cast to object because T is a generic IEnumerable
        var globalCount = collection.Values
            .Sum(x => x?.Cast<object>().Count() ?? 0);

        return TextCommandResult.Success(
            $"Currently seen {name} in current world: {localCount}. Across all worlds: {globalCount}.");
    }
}