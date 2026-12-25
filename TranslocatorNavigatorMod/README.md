# Nf3t - Translocator Navigator

[![A sereph in front of a Translocator](Screenshots/Main.png)](https://mods.vintagestory.at/show/mod/39775)

Mod URL: [https://mods.vintagestory.at/show/mod/39775](https://mods.vintagestory.at/show/mod/39775)

A client side mod that calculates the shortest path between your current position and a target, factoring in translocator jumps as "shortcuts."
It never needs anything on the server; only sharing with other players
([places](#showing-a-place-to-other-players), [translocators](#sharing-translocators)) does.

## Navigator window

Press **Ctrl+T** (rebindable under Controls as "Translocator Navigator") or type `.tlnav` to open the navigator window.

- Enter a **Start** and a **Destination** in the coordinates the game shows (X and Z relative to spawn), or press
  **Here** to use your current position. **Swap** switches them around.
- **Find route** lists the route step by step, e.g. `1. Walk 340 m NE to translocator at 120, 72, -45`,
  `2. Teleport to -3010, 110, 880`, and shows how far the translocators save you. **Copy** puts a step's coordinates
  on the clipboard.
- **Start guidance** shows the current step at the top of the screen, with the distance and direction from where you
  are, and an arrow beside it that points the way relative to where you look (up is straight ahead; for a teleport step, to the translocator to step into). When the target is steeply below or above you, the arrow turns gold: pointing down to a floor line (or up to a ceiling line) when it is nearly straight below (above), or pointing the way with a small down (up) triangle when it is also off to the side. It moves on by itself when you reach each step (or come out of a translocator) and says when you have arrived. Guidance
  survives closing the game: when you come back to that world, the route is planned again from where you are and guidance
  carries on, until you arrive or stop it.
  **Stop guidance** or `.tlnav stop` hides it.

Only translocators you have looked at (or found with Translocator Locator) are known to the mod, so look at the
translocators along your way first.

## World map

A **Translocators** layer on the world map (toggle it in the map's layer list) shows every translocator you know: a teal
diamond where you know where it leads, amber where you don't yet, and a line for each link between two places. Hover a
translocator to see where it is and where it leads. While you are being guided, your destination is a larger gold
diamond (at the edge of the map, in its direction, when it is off-screen).
While you are being guided, the layer shows your route instead: gold lines for walking, teal for the jumps through
translocators (legs already done are dimmed), only the translocators on the route, and the destination.

**Right-click the map** (with the Translocators layer on) for a small menu:

- **Navigate here** plans a route from where you are to that spot (or to the translocator under the mouse) and starts the
  on-screen guidance; chat says how many steps it takes. A spot in land that isn't loaded uses your current height.
- **Add waypoint here** opens the game's usual add-waypoint dialog (the menu replaces opening it straight away).
- **Show to a player...** asks another player to look at that spot, see [below](#showing-a-place-to-other-players). Only there on servers
  with the Map Sharing mod.
- **Stop guidance**, while you are being guided.

Right-clicking an existing waypoint still edits it. Switch the Translocators layer off and right-click opens the game's
add-waypoint dialog straight away again.

## Showing a place to other players

Right-click a spot on the world map and pick **Show to a player...**. A window lists who is online: type a name for the place if you
like, then pick a player, or **Everyone**.

- The other player is asked in chat, with where it is and how far from them. **Show on map** (or `.panmapshow`) opens their map
  at the spot, with a marker that is gone when they close the map. **Decline** turns it down. You are told which.
- Their map never opens by itself. **Everyone** gets the same message without the Decline link, and you get no answers.
- The same player can be asked every 5 seconds, or after 2 minutes if they declined.
- A player without this mod gets a chat message with the game's own map link, which also adds a waypoint.

`.panmapshare [x y z] [name]` opens the same window for coordinates, or for where you stand. `.panmap <x> <y> <z> [name]` centers your own
open map on coordinates and marks them; with the map closed it gives you a link that opens it there. It works on any server.

## Sharing translocators

Two players can exchange the translocators they know, if both agree. `.tlshare ask <player>` asks another player; they get a
message in chat with **Accept** and **Decline** links (or type `.tlshare accept` / `.tlshare decline`).

- Nothing is sent until the other player accepts. Then **both** players get the other's **full list** for this world, so asking
  also means agreeing to send yours.
- What you already know is kept: only translocators that are new to you are added, and destinations you didn't know yet.
- A request expires after 2 minutes, and the same player can't be asked again before that, so nobody can be flooded with
  requests.

Players' games can't reach each other directly, so sharing needs the small server-only mod
[Map Sharing](../CenterMapMod) on the **server**, like showing places does. It passes the messages on and stores nothing. Both players
need Translocator Navigator 2.3.0 or newer. Everything else in this mod works on any server.

## Locations window

[Translocator Locator](../TranslocatorLocatorCmdMod)'s `nav` commands (`.navtl`, `.navore`, ...) and
[Schematic Locator](../SchematicLocatorMod)'s `.navstructure` list what they found in a second window: name, coordinates, distance and direction. **Route** plans a route there from where you stand and
starts the guidance; **Copy** puts the coordinates on the clipboard. The translocators the Locator finds are added to the
known translocators, so you don't have to look at each one first.

## Signal display

Other mods can ask for a hot/cold display instead of a route, for something whose position should not be shown:
[Translocator Locator](../TranslocatorLocatorMod)'s Resonance Lantern uses it to lead to broken translocators. A meter above the hotbar peaks as you aim at
the target (higher the closer it is, and full once you are there), rings round the crosshair pulse faster the closer it is, and the text only says how strong the signal is ("faint",
"weak", "moderate", "strong", "very strong", "intense"); within the last few blocks an arrow points to it (or shows that it is below or above). It never shows coordinates or
distances, and it can show at the same time as route guidance.

Mods send it through the event bus (`nf3ttranslocatornavigator:signal` with `x`, `y`, `z`, `label` and optional `coneFar`,
`coneNear`, `farDistance`, `nearDistance`, `arrowRange`; `nf3ttranslocatornavigator:signal-clear` hides it), so they don't
need this mod installed.

## Routes

The route search tries every known translocator, in both directions, and chains as many as help: walk to a translocator,
come out at its other end, walk to the next one, and so on. Only translocators whose other end is known count.

Other mods can open a route too: [Screenshots](../ScreenshotsMod)' `.shots goto` plans a route to where a screenshot
was taken and starts the guidance.

For mod authors, all through the event bus (no dependency needed): `nf3ttranslocatornavigator:navigate` (a tree with
absolute `x`, `y`, `z` and an optional `label`) plans a route and starts guidance; `nf3ttranslocatornavigator:locations`
(a `title` and a `locations` tree array of `x`, `y`, `z`, `name` and an optional `detail`) fills the locations window;
`nf3ttranslocatornavigator:signal` and `:signal-clear` drive the signal display (see above).

## Commands

| Command        | Description                                                                         |
|----------------|-------------------------------------------------------------------------------------|
| `.tlnav`       | Opens the navigator window. `.tlnav stop` stops the on-screen guidance.             |
| `.pathtl`      | Shortest path to coordinates using known translocators, printed in chat.            |
| `.pathtlhist`  | Shortest path to the previously given target, printed in chat.                      |
| `.counttl`     | Counts the translocators seen by this mod in this world and across all worlds.      |
| `.panmap <x> <y> <z> [name]` | Centers your open map on coordinates and marks them.                  |
| `.panmapshare [x y z] [name]` | Shows a place (yours without coordinates) to a player you pick, or to everyone. |
| `.panmapshow`  | Shows the last place another player shared with you on the map.                      |
| `.tlshare`     | Lists the requests to share translocators that wait for your answer.                |
| `.tlshare ask <player>` | Asks a player to exchange full translocator lists.                         |
| `.tlshare accept [player]`, `.tlshare decline [player]` | Answers a request; the name is only needed if several players asked. |
