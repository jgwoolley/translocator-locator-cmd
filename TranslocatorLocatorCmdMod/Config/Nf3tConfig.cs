using Vintagestory.API.Client;

namespace Nf3t.VintageStory.TranslocatorLocatorCmd;

/// <summary>
/// <c>ModConfig/Nf3tConfig.json</c>: the searches. Each entry in <see cref="Commands"/> becomes two chat commands,
/// <c>.nav</c> + its name (results in the Translocator Navigator window) and <c>.list</c> + its name (results in chat): "ore"
/// gives <c>.navore</c> and <c>.listore</c>. It finds the blocks of every selector carrying its keyword.
/// <para>
/// Configs written before <see cref="CurrentVersion"/> (no <see cref="ConfigVersion"/>) named the searches after their 2.x
/// command ("findore") and gave selectors a map waypoint icon; <see cref="Migrate"/> updates them once, and adds the searches
/// introduced since.
/// </para>
/// </summary>
// ReSharper disable once InconsistentNaming
public class Nf3tConfig
{
    private const string ConfigName = "Nf3tConfig.json";

    /// <summary>The config format written by this version.</summary>
    public const int CurrentVersion = 2;

    /// <summary>The format of this file; 0 (missing) for configs from before format 2.</summary>
    public int ConfigVersion { get; set; }

    public int DefaultSearchRadius { get; set; } = 150;
    public List<BlockSelector> Selectors { get; set; } = new();
    public List<LocatorCommand> Commands { get; set; } = new();

    private static Nf3tConfig GetDefault()
    {
        return new Nf3tConfig
        {
            ConfigVersion = CurrentVersion,
            DefaultSearchRadius = 150,
            Selectors = new List<BlockSelector>
            {
                new("gear-rusty", "brown", ["treasure"]),
                new("loosegears", "brown", ["treasure"]),
                new("tapestry", "blue", ["art", "treasure"]),
                new("painting", "blue", ["art", "treasure"]),
                new("chandelier", "brown", ["art", "treasure"]),
                new("trunk", "brown", ["chest", "treasure"]),
                new("lootvessel", "brown", ["chest", "treasure"]),
                new("storagevessel", "brown", ["chest", "treasure"]),
                new("talldisplaycase", "brown", ["chest", "treasure"]),
                new("displaycase", "brown", ["chest", "treasure"]),
                new("bonysoil", "brown", ["soil"]),
                new("soil-high", "brown", ["soil"]),
                new("soil-compost", "brown", ["soil"]),
                new("rawclay-fire", "orange", ["clay"]),
                new("rawclay-red", "red", ["clay"]),
                new("rawclay-blue", "blue", ["clay"]),
                new("rock-whitemarble", "white", ["marble"]),
                new("rock-redmarble", "red", ["marble"]),
                new("rock-greenmarble", "green", ["marble"]),
                new("looseores", "yellow", ["ore"]),
                new("ore", "red", ["ore"]),
                new("crystal", "black", ["ore"]),
                new("wildbeehives", "yellow", ["bees"]),
                new("skeep", "yellow", ["bees"]),
                new("log-resin", "yellow", ["resin"]),
                new("mushroom", "red", ["plant"]),
                new("fruittree", "red", ["fruit"]),
                new("tallplant-tule", "red", ["plant"]),
                new("tallplant-coopersreed", "red", ["plant"]),
                new("tallplant-papyrus", "red", ["plant"]),
                new("bigberrybush", "red", ["plant"]),
                new("smallberrybush", "red", ["plant"]),
                new("flower", "red", ["plant"]),
                new("crop", "green", ["crop", "plant"])
            },
            Commands = new List<LocatorCommand>
            {
                new("treasure", "Finds nearby treasure, and gears.", false, "treasure"),
                new("art", "Finds nearby tapestries, paintings, and chandeliers.", false, "art"),
                new("chest", "Finds nearby item containers.", false, "chest"),
                new("soil", "Finds nearby bony soil, and high fertility soil.", true, "soil"),
                new("clay", "Finds nearby clay.", true, "clay"),
                new("ore", "Finds nearby ores, and crystals.", true, "ore"),
                new("bees", "Finds nearby bees.", false, "bees"),
                new("resin", "Finds nearby resin.", false, "resin"),
                new("plants", "Finds nearby mushrooms, reeds, bushes, flowers, and crops.", true, "plant"),
                new("fruit", "Finds nearby fruit trees.", false, "fruit"),
                new("marble", "Finds nearby marble.", true, "marble"),
                new("crop", "Finds nearby crops.", true, "crop")
            }
        };
    }

    public static Nf3tConfig Load(ICoreClientAPI api)
    {
        Nf3tConfig? config = null;

        try
        {
            config = api.LoadModConfig<Nf3tConfig>(ConfigName);
        }
        catch (Exception e)
        {
            api.Logger.Error("Failed to load mod config, using defaults. Error: " + e.Message);
        }

        if (config == null)
        {
            api.Logger.Notification("Config missing or invalid, generating default...");
            config = GetDefault();

            // Save the clean default so the user has a valid file to edit
            api.StoreModConfig(config, ConfigName);
        }
        else if (config.Migrate())
        {
            api.Logger.Notification($"[Translocator Locator] Updated ModConfig/{ConfigName} to format {CurrentVersion}.");
            api.StoreModConfig(config, ConfigName);
        }

        return config;
    }

    /// <summary>Dropped from the start of a search's name by <see cref="Migrate"/>: format 1 named them "findore" etc.</summary>
    private const string OldPrefix = "find";

    /// <summary>
    /// Brings a config from an older format up to <see cref="CurrentVersion"/>: search names lose their "find" prefix (the
    /// old selector icons are dropped by not being read any more), and the selectors and searches added since are appended
    /// unless the config already has them. True when it changed anything (so it should be saved).
    /// </summary>
    public bool Migrate()
    {
        if (ConfigVersion >= CurrentVersion) return false;

        foreach (var command in Commands)
            command.Name = SearchName(command.Name);

        // Added in format 2: crops.
        var defaults = GetDefault();
        foreach (var selector in defaults.Selectors.Where(s => s.StartsWith == "crop"))
            if (Selectors.All(s => s.StartsWith != selector.StartsWith)) Selectors.Add(selector);
        foreach (var command in defaults.Commands.Where(c => c.Name == "crop"))
            if (Commands.All(c => c.Name != command.Name && c.Keyword != command.Keyword)) Commands.Add(command);

        ConfigVersion = CurrentVersion;
        return true;
    }

    /// <summary>"findore" → "ore", "ore" → "ore".</summary>
    public static string SearchName(string name)
    {
        name = name.Trim();
        return name.Length > OldPrefix.Length && name.StartsWith(OldPrefix, StringComparison.OrdinalIgnoreCase)
            ? name[OldPrefix.Length..]
            : name;
    }
}