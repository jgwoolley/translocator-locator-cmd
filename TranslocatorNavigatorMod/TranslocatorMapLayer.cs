#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Nf3t.VintageStory.TranslocatorShortestPath;

/// <summary>
/// A world map layer ("Translocators") with the translocators this player knows (see <see cref="Context.KnownTranslocators"/>):
/// a diamond at each (teal when where it leads is known, amber when not yet) and a line for each link between two places.
/// Hovering a translocator names it and where it leads.
/// <para>
/// While the player is being guided it shows the route instead: gold lines for the walks, teal ones for the jumps through
/// translocators (the legs already done dimmed), only the translocators on the route, and the destination as a larger gold
/// diamond, kept at the edge of the map (pointing its way) when it is off-screen.
/// </para>
/// <para>
/// Right-clicking the map opens a small menu (<see cref="GuiDialogMapMenu"/>) instead of the game's add-waypoint dialog straight
/// away: "Navigate here" plans a route from the player to that spot (or to the translocator under the mouse) and starts the
/// guidance, "Add waypoint here" opens the game's dialog as before, and "Show to a player..." (on servers with the Map Sharing
/// mod) asks another player to look at it (<see cref="LocationShareClient"/>). Right-clicking an existing waypoint still edits it, and
/// with the layer switched off right-click opens the game's dialog straight away again.
/// </para>
/// </summary>
public class TranslocatorMapLayer : MapLayer
{
    public const string Code = "nf3ttranslocators";

    /// <summary>The known translocators are re-read this often while the map is open (milliseconds).</summary>
    private const long RefreshMs = 2000;

    /// <summary>A translocator is under the mouse within this many (unscaled) pixels.</summary>
    private const float HoverRadius = 8;

    private static readonly Vec4f LinkedColour = new(0.35f, 0.9f, 0.8f, 1f);
    private static readonly Vec4f UnlinkedColour = new(0.95f, 0.72f, 0.3f, 1f);
    private static readonly Vec4f LineColour = new(0.35f, 0.9f, 0.8f, 0.55f);
    private static readonly Vec4f OutlineColour = new(0f, 0f, 0f, 0.7f);
    private static readonly Vec4f DestinationColour = new(1f, 0.83f, 0.3f, 1f);
    private static readonly Vec4f DestinationCentreColour = new(0.25f, 0.15f, 0.05f, 1f);
    private static readonly Vec4f WalkColour = new(1f, 0.83f, 0.3f, 0.9f);
    private static readonly Vec4f TeleportColour = new(0.35f, 0.9f, 0.8f, 0.9f);

    /// <summary>How much of their colour the route legs already walked keep.</summary>
    private const float DoneAlpha = 0.3f;

    private readonly ICoreClientAPI? capi;
    private MeshRef? quad;
    private readonly Matrixf matrix = new();
    private Vec2f viewA = new(), viewB = new();

    private IReadOnlyList<TranslocatorLink> links = [];
    private List<(SimplePos Pos, bool Linked)> markers = [];
    private long lastRefreshMs = long.MinValue;
    private SimplePos? hovered;
    private bool destinationHovered;

    private GuiDialogMapMenu? menu;
    private GuiDialogAddWayPoint? addWaypointDialog;

    public TranslocatorMapLayer(ICoreAPI api, IWorldMapManager mapSink) : base(api, mapSink)
    {
        capi = api as ICoreClientAPI;
    }

    public override string Title => "Translocators";
    public override string LayerGroupCode => Code;
    public override EnumMapAppSide DataSide => EnumMapAppSide.Client;
    public override bool RequireChunkLoaded => false;

    private TranslocatorNavigatorModSystem ModSystem => api.ModLoader.GetModSystem<TranslocatorNavigatorModSystem>();

    public override void OnLoaded()
    {
        if (capi != null) quad = capi.Render.UploadMesh(QuadMeshUtil.GetQuad());
    }

    public override void OnMapOpenedClient() => Refresh(force: true);

    public override void OnMapClosedClient()
    {
        menu?.TryClose();
        hovered = null;
        destinationHovered = false;
    }

    /// <summary>Re-reads the known translocators (every <see cref="RefreshMs"/>, or now when <paramref name="force"/>).</summary>
    private void Refresh(bool force)
    {
        var known = ModSystem.Context?.KnownTranslocators;
        if (known == null) return;
        var now = api.World.ElapsedMilliseconds;
        if (!force && now - lastRefreshMs < RefreshMs) return;
        lastRefreshMs = now;
        links = TranslocatorLinks.Build(known);
        markers = known.Select(k => (k.Key, k.Value != null)).ToList();
    }

    // ------------------------------------------------------------------ drawing

    public override void Render(GuiElementMap mapElem, float dt)
    {
        if (!Active || capi == null || quad == null) return;
        Refresh(force: false);

        var render = capi.Render;
        var shader = render.GetEngineShader(EnumShaderProgram.Gui);
        shader.Uniform("extraGlow", 0);
        shader.Uniform("applyColor", 0);
        shader.Uniform("noTexture", 1f);
        shader.UniformMatrix("projectionMatrix", render.CurrentProjectionMatrix);

        var bounds = mapElem.Bounds;
        var scale = RuntimeEnv.GUIScale;

        var guidance = ModSystem.Navigator?.Guidance;
        if (guidance != null)
        {
            // The route instead of every link.
            var faded = new Vec4f();
            for (var i = 0; i < guidance.Steps.Count; i++)
            {
                var step = guidance.Steps[i];
                var colour = step.Kind == StepKind.Teleport ? TeleportColour : WalkColour;
                if (i < guidance.Index)
                {
                    faded.Set(colour.R, colour.G, colour.B, colour.A * DoneAlpha);
                    colour = faded;
                }
                DrawLine(shader, mapElem, step.From, step.To, colour, 2.5f * scale, i < guidance.Index ? 49 : 50);
            }
        }
        else
        {
            foreach (var link in links) DrawLine(shader, mapElem, link.A, link.B, LineColour, 1.5f * scale, 50);
        }

        foreach (var (pos, linked) in VisibleMarkers())
        {
            mapElem.TranslateWorldPosToViewPos(Centre(pos), ref viewA);
            if (viewA.X < -10 || viewA.Y < -10 || viewA.X > bounds.OuterWidth + 10 || viewA.Y > bounds.OuterHeight + 10) continue;
            float x = (float)(bounds.renderX + viewA.X), y = (float)(bounds.renderY + viewA.Y);
            var size = (hovered == pos ? 6f : 4.5f) * scale;
            const float diamond = (float)(Math.PI / 4);
            DrawQuad(shader, OutlineColour, x, y, 60, diamond, size + 1.5f * scale, size + 1.5f * scale);
            DrawQuad(shader, linked ? LinkedColour : UnlinkedColour, x, y, 61, diamond, size, size);
        }

        if (Destination() is { } goal) DrawDestination(shader, mapElem, goal, scale);

        shader.Uniform("noTexture", 0f);
    }

    /// <summary>A line between the middles of two blocks, unless it can't cross the map.</summary>
    private void DrawLine(IShaderProgram shader, GuiElementMap mapElem, SimplePos from, SimplePos to, Vec4f colour, float thickness,
        float z)
    {
        var bounds = mapElem.Bounds;
        mapElem.TranslateWorldPosToViewPos(Centre(from), ref viewA);
        mapElem.TranslateWorldPosToViewPos(Centre(to), ref viewB);
        if (OutsideTogether(viewA, viewB, bounds)) return;
        float x1 = (float)(bounds.renderX + viewA.X), y1 = (float)(bounds.renderY + viewA.Y);
        float x2 = (float)(bounds.renderX + viewB.X), y2 = (float)(bounds.renderY + viewB.Y);
        float dx = x2 - x1, dy = y2 - y1;
        var length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (length < 1) return;
        DrawQuad(shader, colour, (x1 + x2) / 2, (y1 + y2) / 2, z, (float)Math.Atan2(dy, dx), length / 2, thickness / 2);
    }

    /// <summary>The translocators drawn (and hoverable): all known ones, or while guiding only those on the route.</summary>
    private IEnumerable<(SimplePos Pos, bool Linked)> VisibleMarkers()
    {
        var navigator = ModSystem.Navigator;
        if (navigator?.Guidance == null) return markers;
        var onRoute = new HashSet<SimplePos>();
        foreach (var step in navigator.Guidance.Steps)
        {
            if (navigator.IsTranslocator(step.From)) onRoute.Add(step.From);
            if (navigator.IsTranslocator(step.To)) onRoute.Add(step.To);
        }
        return markers.Where(m => onRoute.Contains(m.Pos));
    }

    /// <summary>The destination of the route being followed, or null when not guiding.</summary>
    private SimplePos? Destination()
    {
        var navigator = ModSystem.Navigator;
        return navigator?.Guidance != null && navigator.Steps.Count > 0 ? navigator.Goal : null;
    }

    /// <summary>Where the destination is drawn in the map element: clamped to the edge (keeping its direction) when off-screen.</summary>
    private Vec2f DestinationViewPos(GuiElementMap mapElem, SimplePos goal)
    {
        var view = new Vec2f();
        mapElem.TranslateWorldPosToViewPos(Centre(goal), ref view);
        mapElem.ClampButPreserveAngle(ref view, 8);
        return view;
    }

    private void DrawDestination(IShaderProgram shader, GuiElementMap mapElem, SimplePos goal, float scale)
    {
        var view = DestinationViewPos(mapElem, goal);
        float x = (float)(mapElem.Bounds.renderX + view.X), y = (float)(mapElem.Bounds.renderY + view.Y);
        var size = (destinationHovered ? 9f : 7.5f) * scale;
        const float diamond = (float)(Math.PI / 4);
        DrawQuad(shader, OutlineColour, x, y, 70, diamond, size + 2f * scale, size + 2f * scale);
        DrawQuad(shader, DestinationColour, x, y, 71, diamond, size, size);
        DrawQuad(shader, DestinationCentreColour, x, y, 72, diamond, size * 0.4f, size * 0.4f);
    }

    /// <summary>The unit quad (-1..1) at (<paramref name="x"/>, <paramref name="y"/>), turned <paramref name="angle"/> and scaled
    /// to half-sizes <paramref name="halfWidth"/> x <paramref name="halfHeight"/>.</summary>
    private void DrawQuad(IShaderProgram shader, Vec4f colour, float x, float y, float z, float angle, float halfWidth, float halfHeight)
    {
        shader.Uniform("rgbaIn", colour);
        matrix.Set(capi!.Render.CurrentModelviewMatrix).Translate(x, y, z).Rotate(0, 0, angle).Scale(halfWidth, halfHeight, 0);
        shader.UniformMatrix("modelViewMatrix", matrix.Values);
        capi.Render.RenderMesh(quad);
    }

    /// <summary>Both ends beyond the same edge of the map: the line can't cross it.</summary>
    private static bool OutsideTogether(Vec2f a, Vec2f b, ElementBounds bounds) =>
        (a.X < 0 && b.X < 0) || (a.Y < 0 && b.Y < 0) ||
        (a.X > bounds.OuterWidth && b.X > bounds.OuterWidth) || (a.Y > bounds.OuterHeight && b.Y > bounds.OuterHeight);

    private static Vec3d Centre(SimplePos pos) => new(pos.X + 0.5, pos.Y + 0.5, pos.Z + 0.5);

    // ------------------------------------------------------------------ hover

    public override void OnMouseMoveClient(MouseEvent args, GuiElementMap mapElem, StringBuilder hoverText)
    {
        hovered = Active ? TranslocatorAt(args.X, args.Y, mapElem) : null;
        destinationHovered = false;
        var navigator = ModSystem.Navigator;
        if (!Active || navigator == null) return;

        if (Destination() is { } goal)
        {
            var view = DestinationViewPos(mapElem, goal);
            var radius = HoverRadius * 1.5 * RuntimeEnv.GUIScale;
            destinationHovered = Math.Abs(args.X - (mapElem.Bounds.renderX + view.X)) < radius &&
                                 Math.Abs(args.Y - (mapElem.Bounds.renderY + view.Y)) < radius;
            if (destinationHovered)
            {
                var player = ModSystem.Context?.GetPlayerPos();
                hoverText.AppendLine("Navigation destination" + (navigator.Label is { } label ? $": {label}" : ""));
                hoverText.AppendLine(navigator.Coords(goal) + (player is { } p ? $" ({(int)goal.DistanceTo(p)} m)" : ""));
            }
        }

        if (hovered is not { } pos) return;
        hoverText.AppendLine($"Translocator at {navigator.Coords(pos)}");
        var known = ModSystem.Context?.KnownTranslocators;
        if (known != null && known.TryGetValue(pos, out var target) && target is { } exit)
            hoverText.AppendLine($"Leads to {navigator.Coords(exit)} ({(int)pos.DistanceTo(exit)} m)");
        else
            hoverText.AppendLine("Where it leads is not known yet");
        hoverText.AppendLine("Right-click to navigate here");
    }

    /// <summary>The known translocator under the mouse, nearest first, or null.</summary>
    private SimplePos? TranslocatorAt(double mouseX, double mouseY, GuiElementMap mapElem)
    {
        var radius = HoverRadius * RuntimeEnv.GUIScale;
        SimplePos? best = null;
        var bestDistance = double.MaxValue;
        foreach (var (pos, _) in VisibleMarkers())
        {
            mapElem.TranslateWorldPosToViewPos(Centre(pos), ref viewA);
            var dx = mouseX - (mapElem.Bounds.renderX + viewA.X);
            var dy = mouseY - (mapElem.Bounds.renderY + viewA.Y);
            if (Math.Abs(dx) > radius || Math.Abs(dy) > radius) continue;
            var d = dx * dx + dy * dy;
            if (d >= bestDistance) continue;
            best = pos;
            bestDistance = d;
        }
        return best;
    }

    // ------------------------------------------------------------------ right-click menu

    public override void OnMouseUpClient(MouseEvent args, GuiElementMap mapElem)
    {
        // With the layer switched off, right-click does what it does without this mod (the game's add-waypoint dialog).
        if (!Active || args.Button != EnumMouseButton.Right || capi == null) return;
        var mod = ModSystem;
        var navigator = mod.Navigator;
        if (navigator == null) return;

        // What was clicked: a translocator on this layer, else the spot on the map (at ground height where the game knows it).
        var translocator = TranslocatorAt(args.X, args.Y, mapElem);
        var worldPos = new Vec3d();
        mapElem.TranslateViewPosToWorldPos(
            new Vec2f((float)(args.X - mapElem.Bounds.renderX), (float)(args.Y - mapElem.Bounds.renderY)), ref worldPos);
        var goal = translocator ?? GroundAt(worldPos);

        var title = translocator != null ? $"Translocator at {navigator.Coords(goal)}" : navigator.Coords(goal);
        var entries = new List<(string, Action)>
        {
            ("Navigate here", () => mod.NavigateFromMap(goal, translocator != null ? "Translocator" : null)),
            ("Add waypoint here", () => OpenAddWaypoint(mapElem, translocator != null ? new Vec3d(goal.X, goal.Y + 1, goal.Z) : worldPos.AddCopy(0, 1, 0))),
        };
        if (mod.LocationSharing is { Available: true } sharing)
            entries.Add(("Show to a player...", () => sharing.OpenDialog(goal, translocator != null ? "Translocator" : "")));
        if (navigator.Guidance != null) entries.Add(("Stop guidance", navigator.StopGuidance));

        menu?.TryClose();
        menu?.Dispose();
        menu = new GuiDialogMapMenu(capi, title, entries, args.X, args.Y);
        menu.OnClosed += FocusMap;
        menu.TryOpen();
        args.Handled = true;
    }

    /// <summary>The map spot <paramref name="worldPos"/> as a block position, at ground height when that chunk is loaded and the
    /// player's height otherwise (the game only knows the ground where chunks are loaded).</summary>
    private SimplePos GroundAt(Vec3d worldPos)
    {
        var block = worldPos.AsBlockPos;
        var y = capi!.World.BlockAccessor.GetMapChunkAtBlockPos(block) != null
            ? capi.World.BlockAccessor.GetRainMapHeightAt(block) + 1
            : (int)capi.World.Player.Entity.Pos.Y;
        return new SimplePos(block.X, y, block.Z);
    }

    /// <summary>The game's own add-waypoint dialog, as a right-click on the map opens without this layer.</summary>
    private void OpenAddWaypoint(GuiElementMap mapElem, Vec3d worldPos)
    {
        var waypoints = mapElem.mapLayers.OfType<WaypointMapLayer>().FirstOrDefault();
        if (waypoints == null || capi == null) return;
        addWaypointDialog?.TryClose();
        addWaypointDialog?.Dispose();
        addWaypointDialog = new GuiDialogAddWayPoint(capi, waypoints) { WorldPos = worldPos };
        addWaypointDialog.OnClosed += FocusMap;
        addWaypointDialog.TryOpen();
    }

    private void FocusMap()
    {
        var map = api.ModLoader.GetModSystem<WorldMapManager>().worldMapDlg;
        if (map != null && map.IsOpened()) capi?.Gui.RequestFocus(map);
    }

    public override void Dispose()
    {
        quad?.Dispose();
        quad = null;
        menu?.Dispose();
        addWaypointDialog?.Dispose();
        base.Dispose();
    }
}
