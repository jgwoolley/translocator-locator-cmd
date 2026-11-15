# To think about later

Open design questions, not decided yet. Nothing here is implemented.

## Singular search names, with plural aliases

Translocator Locator's search names mix plural and singular for countable things: `bees` and `plants`, but `chest`,
`crop` (and Schematic Locator's `structure`). Typing the other form (`.navcrops`) finds nothing.

Idea:

- Make the names singular throughout (`bees` → `bee`, `plants` → `plant`), matching `chest`, `crop` and `structure`;
  Schematic Locator's per-kind count `.structures` stays plural and so stays distinct.
- Register the other form as an alias for every search, built-in or from the config: the name plus "s", or minus a
  trailing "s" (`.navcrops` = `.navcrop`, `.listbees` = `.listbee`, `.navstructures` = `.navstructure`). Not for `.navtl`.
- Configs still on the old default names (`findbees`, `findplants`) would get the new ones in the config migration.

Best decided before Translocator Locator 3.0.0 is published: renaming commands after a release breaks people's habits.

## Bar height that keeps changing far away

The signal display (Translocator Navigator's meter, Resonance Lantern's light and hum) only takes distance into account
within `FarDistance` (500 blocks): beyond it, aiming at the target always peaks at 0.6, the baseline is 0, the pulse sits
at its slowest and the word is "faint". A target 9 km away reads the same as one 600 blocks away.

Idea: make closeness logarithmic over the whole range, out to about 10,000 blocks, so every halving of the distance raises
the peak by a similar step (roughly 0.20 at 9 km, 0.30 at 3 km, 0.40 at 1 km, 0.46 at 500, 0.55 at 150, 0.66 at 50,
0.85 at 10, full on arrival), with the pulse on the same scale and one more word ("very faint" beyond 2,000 blocks). The
baseline (glow without aiming) would stay within the last ~50 blocks so turning still matters far away. Lives in
`TranslocatorNavigatorMod/Core/Signal.cs` (`Closeness`, `Peak`, `PulseRate`, `Band`), shared by both mods.

Related, decided against: re-targeting the lantern to a nearer broken translocator when the player moves or teleports. It
keeps its target until the player skips it.
