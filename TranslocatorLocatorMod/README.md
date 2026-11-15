# GildedChronicles - Translocator Locator

![The Resonance Lantern](Screenshots/Main.png)

Adds the **Resonance Lantern**, a Jonas device that leads you to **broken translocators** by hot and cold: no coordinates,
no map marker. (Not to be confused with [Translocator Locator (Command)](../TranslocatorLocatorCmdMod), whose `.navtl` lists
the translocators in the loaded area around you.) Hold it and look around; when you aim at the nearest broken translocator its light swells and pulses and it hums louder and higher. Placed, it
is a lantern like any other. Required on both client and server.

## Searching

Hold the lantern in either hand (with charge left) and it starts listening for the nearest broken translocator:

- **Aiming at it** makes the light brighter and pulse harder, and the hum louder and higher; a soft tick marks each pulse.
  Up and down count: a translocator deep underground answers best when you look down at it, but just turning towards it
  (unless it is steeply below or above) already gives at least half.
- **Getting closer** warms the signal on its own, whichever way you face: the lantern glows a little, and the pulse gets
  faster. It changes fastest in the last 50 blocks, so every few steps show.
- **How exactly you have to aim** narrows on the way in, from about ±60° at 500 blocks to ±15° at 40 blocks. In the last
  20 blocks it widens again, as the translocator would look bigger (about ±27° at 10 blocks, ±45° at 5).
- **Right-click the air** (not a block: that places the lantern) to move on to the next nearest broken translocator. Once every
  one in range was skipped, the lantern turns back to the nearest.
- A translocator someone has **repaired** is skipped as soon as you are close enough for its chunk to load.

With [Translocator Navigator](../TranslocatorNavigatorMod) (2.2.0 or later) installed, its signal display shows the same
signal on screen: a meter above the hotbar that peaks as you aim at it (higher the closer you are, and full once you are there), rings that
pulse round the crosshair, and, within the last 15 blocks, an arrow (or a below/above marker when it is steeply under or over you). It still never shows coordinates or distances, only "faint", "weak", "moderate", "strong", "very strong" and
"intense". Without
the Navigator the lantern says once in chat that it can show more, and works by light and sound alone.

Only translocators the world has generated count: those in land someone has explored, in the map regions loaded around the
players on the server, up to 3000 blocks away. The client is sent the position of the translocator being sensed (so the meter
answers instantly); it is only ever shown as hot and cold.

## Charge

A new lantern is empty. Put it in the crafting grid with a **temporal gear** to charge it fully; a full lantern does not take
another gear. One gear lasts **an hour of searching**, and charge is only used while the lantern is held (creative players use
none). Its tooltip shows how much is left. Out of charge, a held lantern is a dim lamp.

## As a lamp

Place it on the ground, on a wall or hanging from a ceiling, like a vanilla lantern (light 16, translocator teal). Right-click
it with an empty hand to pick it up again; it keeps its charge, and looking at it shows how much.

## Crafting

Grid, 3×3:

| | | |
|---|---|---|
| Clear quartz | Copper nails and strips ×4 | Clear quartz |
| Clear quartz | Finely balanced oscillator (Jonas sub-assembly) | Clear quartz |
| Cupronickel plate | Metal parts | Cupronickel plate |

Charging: the lantern and a temporal gear anywhere in the grid.

## Server settings

`ModConfig/nf3ttranslocatorlocator.json`:

| Setting | Default | Meaning |
|---|---|---|
| `SearchRadius` | 3000 | Broken translocators further than this (blocks, horizontally) are not sensed. |
| `SecondsPerGear` | 3600 | Seconds of searching one temporal gear gives. |
| `DrainInCreative` | false | Whether creative players use charge. |
| `StructureCodes` | `["gates"]` | Worldgen structures that hold a translocator (the part of the structure's code after the last `/`). |
| `ConeFarDegrees`, `ConeNearDegrees` | 60, 15 | How exactly you have to aim at it far away and at `NearDistance` (half the cone, in degrees). Close up the cone widens again, as the target looks bigger. |
| `FarDistance`, `NearDistance` | 500, 40 | Where "far away" and "close up" start (blocks). |
| `ArrowRange` | 15 | Within this many blocks the Navigator's arrow points to it. |

## How it works

The server finds translocators through the structures worldgen records in each map region (vanilla's `gates`), so it senses
them long before their chunks are loaded; a gate is only a few blocks across, so the middle of its box is close enough until
the chunk loads, and then the box is searched for the `statictranslocator-broken-*` block itself. It sends the client the
target only when it changes. The client works out the meter, light and hum every frame from where the player looks, with the
same maths as the Navigator's signal display (`TranslocatorNavigatorMod/Core/Signal.cs`, compiled into both mods), and tells
the Navigator through the event bus (`nf3ttranslocatornavigator:signal`), so neither mod needs the other.

The model is generated from the vanilla large lantern by `CreateImages/translocatorfinder/generate.py`.
