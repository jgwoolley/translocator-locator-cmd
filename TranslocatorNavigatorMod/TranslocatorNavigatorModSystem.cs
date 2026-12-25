#nullable enable

using System.Collections.Generic;
using System.Linq;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

public class TranslocatorNavigatorModSystem : ModSystem
{
    public const string HotkeyCode = "nf3ttranslocatornavigator";

    /// <summary>Event bus message that plans a route from the player to a position and starts guidance.</summary>
    public const string NavigateEvent = "nf3ttranslocatornavigator:navigate";

    /// <summary>
    /// Event bus message that shows the hot/cold signal display for a position without showing the position (see
    /// <see cref="HudSignal"/>): a tree with absolute "x", "y", "z" ints, a "label" (what is sensed, e.g. "Broken translocator")
    /// and optional doubles "coneFar", "coneNear" (degrees), "farDistance", "nearDistance" and "arrowRange" (blocks), see
    /// <see cref="SignalShape"/>. Sending it again moves the signal to the new position.
    /// </summary>
    public const string SignalEvent = "nf3ttranslocatornavigator:signal";

    /// <summary>Event bus message that hides the signal display (no data needed).</summary>
    public const string SignalClearEvent = "nf3ttranslocatornavigator:signal-clear";

    /// <summary>
    /// Event bus message that lists places in the locations window, each with a Route button (e.g. Schematic Locator's
    /// <c>.navstructure</c>): a tree with a "title" string and a "locations" tree array, each entry with absolute "x", "y", "z"
    /// ints, a "name" and an optional "detail" (see <see cref="NavigatorLocation"/>).
    /// </summary>
    public const string LocationsEvent = "nf3ttranslocatornavigator:locations";

    private GuiDialogNavigator? dialog;
    private GuiDialogLocations? locationsDialog;
    private HudSignal? signalHud;
    private ShareClient? shareClient;

    /// <summary>
    /// The known translocators and the last route, saved in <c>ModData/Nf3tData.json</c>. Other mods that depend on this one
    /// (Translocator Locator) record the translocators they find here. Null until the client side has started.
    /// </summary>
    public Context? Context { get; private set; }

    /// <summary>The route shown in the window and followed by the HUD. Null until the client side has started.</summary>
    public Navigator? Navigator { get; private set; }

    public override bool ShouldLoad(EnumAppSide side)
    {
        return side == EnumAppSide.Client;
    }

    /// <summary>Shows places on the map to other players. Null until the client side has started.</summary>
    public LocationShareClient? LocationSharing { get; private set; }

    // Before the mods that depend on this one, so Context is set when their StartClientSide runs.
    public override double ExecuteOrder()
    {
        return 0.05;
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        var context = new Context(api);

        context.Load();
        Context = context;

        CreateGameTickListeners(api, context);
        CreatePathCommand(api, context);
        CreatePathHistoryCommand(api, context);
        CreateCountTranslocatorCommand(api, context);
        CreateNavigatorGui(api, context);

        // Not connected on a server without the Map Sharing mod: sharing is not offered then, everything else works.
        var shareChannel = api.Network.RegisterChannel(ShareChannel.Name);
        ShareChannel.RegisterMessages(shareChannel);
        shareClient = new ShareClient(api, shareChannel, () => Context);
        LocationSharing = new LocationShareClient(api, shareChannel, () => Context);

        ResumeGuidanceWhenReady(api, context);

        // The "Translocators" world map layer, with "Navigate here" on right-click. Registered before the map creates its layers.
        api.ModLoader.GetModSystem<WorldMapManager>().RegisterMapLayer<TranslocatorMapLayer>(TranslocatorMapLayer.Code, 0.75);
    }

    /// <summary>Plans a route from the player to <paramref name="goal"/>, starts the HUD guidance and shows the route.</summary>
    public void NavigateTo(SimplePos goal, string? label = null)
    {
        if (Navigator == null || Context == null || dialog == null) return;
        Navigator.FindRoute(Context.GetPlayerPos(), goal, string.IsNullOrWhiteSpace(label) ? null : label);
        Navigator.StartGuidance();
        dialog.ShowRoute();
    }

    /// <summary>
    /// Guidance carries on after the game was closed: once the player is in the world, the route to the saved destination is
    /// planned again from where they are, and guidance starts.
    /// </summary>
    private void ResumeGuidanceWhenReady(ICoreClientAPI api, Context context)
    {
        long listener = 0;
        listener = api.Event.RegisterGameTickListener(_ =>
        {
            if (api.World.Player?.Entity == null || Navigator == null) return;
            api.Event.UnregisterGameTickListener(listener);
            if (context.SavedGuidance is not { } saved || Navigator.Guidance != null) return;

            Navigator.FindRoute(context.GetPlayerPos(), saved.Goal, saved.Label);
            var where = (saved.Label == null ? "" : saved.Label + " at ") + Navigator.Coords(saved.Goal);
            if (Navigator.Steps.Count == 0)
            {
                context.SavedGuidance = null;
                api.ShowChatMessage($"Translocator Navigator: no route to {where} any more, guidance stopped.");
                return;
            }
            Navigator.StartGuidance();
            api.ShowChatMessage($"Translocator Navigator: still guiding you to {where} ({Navigator.Steps.Count} step(s)). " +
                                ".tlnav stop ends it.");
        }, 1000);
    }

    /// <summary>
    /// "Navigate here" on the world map: plans a route from the player to <paramref name="goal"/> and starts the HUD guidance,
    /// without opening the navigator window over the map; says in chat how it went.
    /// </summary>
    public void NavigateFromMap(SimplePos goal, string? label = null)
    {
        if (Navigator == null || Context == null) return;
        Navigator.FindRoute(Context.GetPlayerPos(), goal, label);
        var where = (label == null ? "" : label + " at ") + Navigator.Coords(goal);
        if (Navigator.Steps.Count == 0)
        {
            Context.ClientApi.ShowChatMessage($"Translocator Navigator: no route to {where}.");
            return;
        }
        Navigator.StartGuidance();
        var teleports = Navigator.Steps.Count(step => step.Kind == StepKind.Teleport);
        Context.ClientApi.ShowChatMessage(
            $"Translocator Navigator: guiding you to {where}, {Navigator.Steps.Count} step(s)" +
            (teleports > 0 ? $", {teleports} through translocators" : "") + ".");
    }

    /// <summary>Shows the hot/cold signal display for <paramref name="target"/>, or moves it there.</summary>
    public void ShowSignal(SignalTarget target)
    {
        signalHud?.Show(target);
    }

    /// <summary>Hides the signal display.</summary>
    public void ClearSignal()
    {
        signalHud?.Clear();
    }

    /// <summary>Opens the locations window with these places, each with a button to route there.</summary>
    public void ShowLocations(string title, IReadOnlyList<NavigatorLocation> locations)
    {
        locationsDialog?.Show(title, locations);
    }

    private void CreateNavigatorGui(ICoreClientAPI api, Context context)
    {
        var navigator = new Navigator(context);
        Navigator = navigator;
        var dialog = new GuiDialogNavigator(api, navigator);
        this.dialog = dialog;
        locationsDialog = new GuiDialogLocations(api, navigator, location => NavigateTo(location.Pos, location.Name));
        var hud = new HudNavigator(api, navigator);
        navigator.Changed += () =>
        {
            hud.Refresh();
            dialog.Refresh();
        };

        // The HUD distance changes as the player moves, so refresh it every tick while guiding.
        api.Event.RegisterGameTickListener(_ =>
        {
            if (navigator.Guidance == null) return;
            navigator.Tick();
            hud.Refresh();
        }, 250);

        // Other mods (e.g. Screenshots' ".shots goto") ask for a route through the event bus, so neither mod needs the
        // other installed: a tree with absolute "x", "y", "z" ints and an optional "label".
        api.Event.RegisterEventBusListener((string _, ref EnumHandling handling, IAttribute data) =>
        {
            if (data is not ITreeAttribute tree || !tree.HasAttribute("x") || !tree.HasAttribute("z")) return;
            NavigateTo(new SimplePos(tree.GetInt("x"), tree.GetInt("y"), tree.GetInt("z")), tree.GetString("label"));
            handling = EnumHandling.PreventSubsequent;
        }, filterByEventName: NavigateEvent);

        signalHud = new HudSignal(api);
        api.Event.RegisterEventBusListener((string _, ref EnumHandling handling, IAttribute data) =>
        {
            if (data is not ITreeAttribute tree || !tree.HasAttribute("x") || !tree.HasAttribute("z")) return;
            var defaults = new SignalShape();
            var shape = new SignalShape(
                tree.GetDouble("coneFar", defaults.ConeFarDegrees),
                tree.GetDouble("coneNear", defaults.ConeNearDegrees),
                tree.GetDouble("farDistance", defaults.FarDistance),
                tree.GetDouble("nearDistance", defaults.NearDistance),
                tree.GetDouble("arrowRange", defaults.ArrowRange));
            var label = tree.GetString("label");
            ShowSignal(new SignalTarget(tree.GetInt("x"), tree.GetInt("y"), tree.GetInt("z"),
                string.IsNullOrWhiteSpace(label) ? "Signal" : label, shape));
            handling = EnumHandling.PreventSubsequent;
        }, filterByEventName: SignalEvent);
        api.Event.RegisterEventBusListener((string _, ref EnumHandling handling, IAttribute _) =>
        {
            ClearSignal();
            handling = EnumHandling.PreventSubsequent;
        }, filterByEventName: SignalClearEvent);
        api.Event.RegisterEventBusListener((string _, ref EnumHandling handling, IAttribute data) =>
        {
            if (data is not ITreeAttribute tree) return;
            var locations = new List<NavigatorLocation>();
            if (tree["locations"] is TreeArrayAttribute entries)
                foreach (var entry in entries.value)
                    locations.Add(new NavigatorLocation(
                        entry.GetString("name") ?? "?",
                        new SimplePos(entry.GetInt("x"), entry.GetInt("y"), entry.GetInt("z")),
                        entry.GetString("detail")));
            var title = tree.GetString("title");
            ShowLocations(string.IsNullOrWhiteSpace(title) ? "Locations" : title, locations);
            handling = EnumHandling.PreventSubsequent;
        }, filterByEventName: LocationsEvent);

        api.Input.RegisterHotKey(HotkeyCode,"Translocator Navigator", GlKeys.T, HotkeyType.GUIOrOtherControls,
            ctrlPressed: true);
        api.Input.SetHotKeyHandler(HotkeyCode, _ => ToggleDialog(dialog));

        api.ChatCommands.Create("tlnav")
            .WithDescription("Opens the Translocator Navigator window to plan a route using known translocators.")
            .HandleWith(_ =>
            {
                if (!dialog.IsOpened()) dialog.TryOpen();
                return TextCommandResult.Success();
            })
            .BeginSubCommand("stop")
            .WithDescription("Stops the on-screen route guidance.")
            .HandleWith(_ =>
            {
                if (navigator.Guidance == null) return TextCommandResult.Success("No route is being guided.");
                navigator.StopGuidance();
                return TextCommandResult.Success("Route guidance stopped.");
            })
            .EndSubCommand();
    }

    private static bool ToggleDialog(GuiDialog dialog)
    {
        if (dialog.IsOpened()) dialog.TryClose();
        else dialog.TryOpen();
        return true;
    }

    private static void CreateGameTickListeners(ICoreClientAPI api, Context context)
    {
        api.Event.LeaveWorld += () => context.Save();

        api.Event.RegisterGameTickListener(_ => context.Save(), 5000);
        api.Event.RegisterGameTickListener(_ =>
        {
            if (!api.Input.MouseGrabbed || api.World.Player.Entity.State != EnumEntityState.Active) return;

            var selection = api.World.Player.CurrentBlockSelection;
            if (selection == null) return;

            if (api.World.BlockAccessor.GetBlockEntity(selection.Position) is BlockEntityStaticTranslocator
                translocator)
            {
                var source = new SimplePos
                    { X = selection.Position.X, Y = selection.Position.Y, Z = selection.Position.Z };

                if (translocator.TargetLocation != null)
                {
                    var target = new SimplePos
                    {
                        X = translocator.TargetLocation.X, Y = translocator.TargetLocation.Y,
                        Z = translocator.TargetLocation.Z
                    };
                    context.AddTranslocator(source, target);
                    context.AddTranslocator(target, source);
                }
                else
                {
                    context.AddTranslocator(source, null);
                }
            }
        }, 200);
    }

    private static void CreatePathCommand(ICoreClientAPI api, Context context)
    {
        api.ChatCommands.Create("pathtl")
            .WithDescription(
                "Find shortest path to coordinates using known translocators, by specifying an optional target location, and start location. Or will fall back to previous target location, and current player position.")
            .WithArgs(api.ChatCommands.Parsers.OptionalWorldPosition("goal"),
                api.ChatCommands.Parsers.OptionalWorldPosition("start"))
            .HandleWith(args =>
            {
                var playerPos = context.GetPlayerPos();

                var goalArg = Context.GetSimplePos((Vec3d)args[0]);
                var startArg = Context.GetSimplePos((Vec3d)args[1]);

                if (goalArg == startArg)
                {
                    if (context.SaveData.LastTranslocatorPathPerSavegame.TryGetValue(
                            context.ClientApi.World.SavegameIdentifier, out var path))
                        return CreateHandle(context, playerPos, path.GoalPos);

                    return TextCommandResult.Error(
                        "Did not find existing history, please provide at least one argument.");
                }

                return CreateHandle(context, playerPos, goalArg);
            });
    }

    private static void CreatePathHistoryCommand(ICoreClientAPI api, Context context)
    {
        api.ChatCommands.Create("pathtlhist")
            .WithDescription(
                "Find shortest path to coordinates using known translocators with the previously given start and target location. Fails if none found.")
            .WithArgs()
            .HandleWith(_ =>
            {
                var playerPos = context.GetPlayerPos();

                if (context.SaveData.LastTranslocatorPathPerSavegame.TryGetValue(
                        context.ClientApi.World.SavegameIdentifier, out var path))
                    return CreateHandle(context, playerPos, path.GoalPos);

                return TextCommandResult.Error("Did not find existing history.");
            });
    }

    private static void CreateCountTranslocatorCommand(ICoreClientAPI api, Context context)
    {
        api.ChatCommands.Create("counttl")
            .WithDescription(
                "Counts the translocators seen by this mod within this world, as well as any others. Translocators are stored on the client system to prevent duplication.")
            .WithArgs()
            .HandleWith(_ =>
                context.GetCollectionPerSaveCount("translocators", context.SaveData.TranslocatorsPerSavegame));
    }

    private static TextCommandResult CreateHandle(Context context, SimplePos playerPos,
        SimplePos goalPos)
    {
        var result = context.CalculatePath(playerPos, goalPos);

        var birdsEyeDistance = result.GetBirdsEyeDistance();

        if (result.IsFounded())
        {
            var steps = string.Join(" to ",
                result.Path.Select(p => p.ToRelativeString(context.DefaultSpawnPosition)));

            return TextCommandResult.Success(
                $"<strong>Next:</strong> {result.GetNextStep()?.ToRelativeString(context.DefaultSpawnPosition, playerPos)}\n<strong>Path distance:</strong> {result.GetTotalDistance()} block(s).\n<strong>Birds eye distance:</strong> {result.GetBirdsEyeDistance()} block(s).\n<strong>Path Count:</strong> {result.Path.Count}\n<strong>Full Path:</strong> {steps}");
        }

        return TextCommandResult.Success(
            $"No translocator shortcut found. Birds eye distance {birdsEyeDistance}");
    }
}