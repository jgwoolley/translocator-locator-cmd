#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.SchematicLocator;

public class SchematicLocatorModSystem : ModSystem
{
    private const string NavigatorModId = "nf3ttranslocatornavigator";

    /// <summary>Translocator Navigator's event bus message for its locations window, since <see cref="NavigatorLocationsSince"/>.</summary>
    private const string NavigatorLocationsEvent = "nf3ttranslocatornavigator:locations";
    private static readonly System.Version NavigatorLocationsSince = new(2, 2, 0);

    public const string Title = "Schematic Locator";
    public const string NetworkChannel = "nf3tschematiclocator";
    public const string HotkeyCode = "nf3tschematiclocator";
    
    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        var networkChannel = api.Network.RegisterChannel(NetworkChannel);
        networkChannel.RegisterMessageType<SchematicSearchRequest>();
        networkChannel.RegisterMessageType<SchematicSearchResults>();
        networkChannel.RegisterMessageType<SchematicContentRequest>();
        networkChannel.RegisterMessageType<SchematicContentResult>();
        networkChannel.RegisterMessageType<StructureQueryRequest>();
        networkChannel.RegisterMessageType<StructureQueryResult>();
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        base.StartClientSide(api);
        
        var dialog = new SchematicSearchDialog(api);
        
        var networkChannel = api.Network.GetChannel(NetworkChannel);
        networkChannel.SetMessageHandler<SchematicSearchResults>(packet =>
        {
            api.Logger.Debug($"SchematicSearchResults (Client): Receiving {packet.Results.Count} result(s)");
            dialog.Update(packet);
        });
        networkChannel.SetMessageHandler<SchematicContentResult>(packet =>
        {
            api.Logger.Debug("SchematicContentResult (Client): Received Schematic Json: " + packet.AssetLocation);
            
            var worldEditDir = Path.Combine(GamePaths.DataPath, "WorldEdit");
            
            // Make sure the directory exists
            Directory.CreateDirectory(worldEditDir);
            
            var filename = packet.AssetLocation.Split('/').Last();
            var filenameWithoutExt = Path.GetFileNameWithoutExtension(filename);
            var filePath = Path.Combine(worldEditDir, filename);
            File.WriteAllText(filePath, packet.Content);
            
            var schematic = JsonUtil.FromString<BlockSchematic>(packet.Content);
            var message = "Received Schematic Json: " + packet.AssetLocation.ToString();
            if (schematic != null)
            {
                message += ": " + schematic.SizeX + "x" + schematic.SizeY + "x" + schematic.SizeZ;
            }

            var command = $"/we imp {filenameWithoutExt}";
            message += $"\nTo spawn it\n/we start\n/we end\n{command}.\nThe last command has been put in your clipboard: {command}";
            
            api.Forms.SetClipboardText(command);
            api.ShowChatMessage(message);
        });
        
        networkChannel.SetMessageHandler<StructureQueryResult>(packet => ShowStructures(api, packet));
        RegisterClientStructureCommands(api, networkChannel);

        api.Input.RegisterHotKey(hotkeyCode: HotkeyCode, name: Title, key: GlKeys.Y, type: HotkeyType.GUIOrOtherControls, shiftPressed: false, ctrlPressed: true, altPressed: false);
        api.Input.SetHotKeyHandler(HotkeyCode, _ =>
        {
            if (dialog.IsOpened())
            {
                dialog.TryClose();
            }
            dialog.TryOpen();
            return true;
        });
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        base.StartServerSide(api);
        StructureCommands.Register(api);
        var config = LoadConfig(api);
        var networkChannel = api.Network.GetChannel(NetworkChannel);
        networkChannel.SetMessageHandler<StructureQueryRequest>((fromPlayer, packet) =>
            networkChannel.SendPacket(StructureCommands.Answer(api, fromPlayer, packet, config), [fromPlayer]));
        networkChannel.SetMessageHandler<SchematicSearchRequest>((
            fromPlayer, packet) =>
        {
            var results = FindSchematicsCommand(api, packet);
            var message = new SchematicSearchResults
            {
                Results = results
            };
            api.Logger.Debug($"Sending results [{results.Count}] packet: {packet} to {fromPlayer}");
            networkChannel.SendPacket(message, [fromPlayer]);
        });
        networkChannel.SetMessageHandler<SchematicContentRequest>((fromPlayer, packet) =>
        {
            api.Logger.Debug($"SchematicContentRequest (Server): Looking up {packet.AssetLocation}");
            var schematic = api.Assets.Get<BlockSchematic>(packet.AssetLocation);
            var response = new SchematicContentResult()
            {
                AssetLocation = packet.AssetLocation,
                Content = schematic.ToJson(),
            };
            networkChannel.SendPacket(response, [fromPlayer]);
            api.Logger.Debug($"SchematicContentRequest (Server): Sent {packet.AssetLocation}");
        });
    }
    
    /// <summary>
    /// The server's answer: errors and <c>.structures</c> as text; a search's results in chat (<c>.liststructure</c>, as
    /// Translocator Locator's <c>.listtl</c> shows them) or in Translocator Navigator's locations window (<c>.navstructure</c>,
    /// falling back to chat when the Navigator is missing or too old).
    /// </summary>
    private static void ShowStructures(ICoreClientAPI api, StructureQueryResult packet)
    {
        if (!packet.Success)
        {
            api.ShowChatMessage($"<font color=\"#ff8080\">{packet.Text}</font>");
            return;
        }
        if (packet.Structures.Count == 0)
        {
            api.ShowChatMessage(packet.Text);
            return;
        }
        if (packet.ForNavigator)
        {
            if (ShowInNavigator(api, packet))
            {
                api.ShowChatMessage(StructureCommands.FoundLine(packet));
                return;
            }
            api.ShowChatMessage("Translocator Navigator 2.2.0 or later isn't installed, so here they are in chat:");
        }
        var spawn = api.World.DefaultSpawnPosition.AsBlockPos;
        api.ShowChatMessage(StructureCommands.ChatText(packet, spawn.X, spawn.Z));
    }

    /// <summary>
    /// A search's results in Translocator Navigator's locations window, each with a Route button, through the event bus (so
    /// neither mod needs the other). False when the Navigator is missing or older than 2.2.0 (which has no such message).
    /// </summary>
    private static bool ShowInNavigator(ICoreClientAPI api, StructureQueryResult packet)
    {
        var version = api.ModLoader.IsModEnabled(NavigatorModId) ? api.ModLoader.GetMod(NavigatorModId)?.Info?.Version : null;
        if (!Version.TryParse(version, out var parsed) || parsed < NavigatorLocationsSince) return false;

        var entries = packet.Structures.Select(s =>
        {
            var entry = new TreeAttribute();
            entry.SetInt("x", s.X);
            entry.SetInt("y", s.Y);
            entry.SetInt("z", s.Z);
            entry.SetString("name", s.Kind);
            // The schematic it picked, when the code names one (s-kitchen1.json/undergroundruin); the window shows the distance.
            var slash = s.Code.LastIndexOf('/');
            if (slash > 0) entry.SetString("detail", s.Code[..slash]);
            return entry;
        }).ToArray();
        var data = new TreeAttribute();
        data.SetString("title", $".navstructure {packet.Filter} within {packet.Radius} blocks");
        data["locations"] = new TreeArrayAttribute(entries);
        api.Event.PushEvent(NavigatorLocationsEvent, data);
        return true;
    }

    /// <summary>
    /// <c>.structures</c>, <c>.liststructure</c> and <c>.navstructure</c> (named like Translocator Locator's <c>.listtl</c> /
    /// <c>.navtl</c>): the server's <c>/structures</c> and <c>/liststructure</c>, asked for over the network so they work for
    /// players who may not run server commands (when the server allows it, see <see cref="SchematicLocatorConfig"/>).
    /// </summary>
    private static void RegisterClientStructureCommands(ICoreClientAPI api, IClientNetworkChannel networkChannel)
    {
        var parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("structures")
            .WithDescription("Asks the server which kinds of generated structures are near you (in loaded map regions): how many, and the nearest.")
            .WithArgs(parsers.OptionalInt("radius", StructureCommands.DefaultRadius))
            .HandleWith(args => Ask(new StructureQueryRequest { Radius = (int)args[0] }));
        api.ChatCommands.Create("navstructure")
            .WithDescription("Finds the nearest generated structures whose code matches a filter (part of the code, or a pattern with *), e.g. .navstructure shrine. Lists them in the Translocator Navigator window, with a route to each.")
            .WithArgs(parsers.Word("filter"), parsers.OptionalInt("radius", StructureCommands.DefaultRadius))
            .HandleWith(args => Ask(new StructureQueryRequest { Filter = (string)args[0], Radius = (int)args[1], ForNavigator = true }));
        api.ChatCommands.Create("liststructure")
            .WithDescription("Finds the nearest generated structures whose code matches a filter (part of the code, or a pattern with *), e.g. .liststructure shrine. Lists them in chat.")
            .WithArgs(parsers.Word("filter"), parsers.OptionalInt("radius", StructureCommands.DefaultRadius))
            .HandleWith(args => Ask(new StructureQueryRequest { Filter = (string)args[0], Radius = (int)args[1] }));
        return;

        TextCommandResult Ask(StructureQueryRequest request)
        {
            if (!networkChannel.Connected)
                return TextCommandResult.Error("The server doesn't have Schematic Locator installed.");
            networkChannel.SendPacket(request);
            return TextCommandResult.Success();
        }
    }

    private static SchematicLocatorConfig LoadConfig(ICoreServerAPI api)
    {
        SchematicLocatorConfig config;
        try
        {
            config = api.LoadModConfig<SchematicLocatorConfig>(SchematicLocatorConfig.FileName) ?? new SchematicLocatorConfig();
        }
        catch (System.Exception e)
        {
            api.Logger.Error("[{0}] could not read ModConfig/{1}, using defaults: {2}", NetworkChannel,
                SchematicLocatorConfig.FileName, e.Message);
            config = new SchematicLocatorConfig();
        }
        api.StoreModConfig(config, SchematicLocatorConfig.FileName);
        return config;
    }

    private static List<SchematicSearchResult> FindSchematicsCommand(ICoreServerAPI api, SchematicSearchRequest request)
    {
        var assets = api.Assets.GetMany<BlockSchematic>(api.Logger, "worldgen/schematics/", string.IsNullOrEmpty(request.Domain) ? null: request.Domain);
        var results = new List<SchematicSearchResult>();
        foreach (var (asset, schematic) in assets)
        {
            try
            {
                var paletteIds = new HashSet<int>();
                foreach (var (paletteId, blockCode) in schematic.BlockCodes)
                {
                    if (Utils.MatchAssetLocation(api, blockCode, request.SearchBlockPrefix))
                    {
                        paletteIds.Add(paletteId);
                    }
                }

                if(paletteIds.Count == 0) continue;
                
                var tree = new TreeAttribute();
                using var ms = new MemoryStream();
                var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);
                for (var positionId = 0; positionId < schematic.BlockIds.Count; positionId++)
                {
                    var paletteId = schematic.BlockIds[positionId];
                    var blockCode = schematic.BlockCodes[paletteId];
                    if (!paletteIds.Contains(paletteId)) continue;
                    if (string.IsNullOrEmpty(request.TreeKey))
                    {
                        results.Add(new SchematicSearchResult()
                        {
                            AssetLocation = asset,
                            MatchedBlock = blockCode.ToShortString(),   // with its domain for mod blocks (the client looks it up)
                            Count = 1,
                        });
                        continue;
                    }
                    
                    var packedCoordinate = schematic.Indices[positionId];
                    if (schematic.BlockEntities.TryGetValue(packedCoordinate, out var rawBlockEntity))
                    {
                        if (rawBlockEntity == null) continue;
                        var beBytes = Ascii85.Decode(rawBlockEntity);
                        if (beBytes == null) continue;
                        
                        ms.SetLength(0);
                        ms.Write(beBytes, 0, beBytes.Length);
                        ms.Position = 0;

                        tree.FromBytes(reader);

                        var actualTreeValue = tree.GetAsString(request.TreeKey);
                        if (actualTreeValue == null) continue;
                        if (!string.IsNullOrEmpty(request.TreeValue))
                        {
                            if (!actualTreeValue.StartsWith(request.TreeValue)) continue;
                        }

                        results.Add(new SchematicSearchResult()
                        {
                            AssetLocation = asset,
                            MatchedBlock = blockCode.ToShortString(),   // with its domain for mod blocks (the client looks it up)
                            Count = 1,
                        });
                    }
                }
            }
            catch (System.Exception e)
            {
                api.Logger.Error($"Failed to load schematic {asset}: {e}");
            }
        }
        
        return results.GroupBy(result => new { result.AssetLocation, result.MatchedBlock }).Select(group => new SchematicSearchResult
        {
            AssetLocation = group.Key.AssetLocation,
            MatchedBlock = group.Key.MatchedBlock,
            Count = group.Sum(result => result.Count)
        }).ToList();
    }
}