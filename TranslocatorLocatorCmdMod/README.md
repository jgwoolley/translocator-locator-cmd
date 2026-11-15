# Nf3t - Translocator Locator (Command)

[![A sereph in front of a Translocator](Screenshots/Main.png)](https://mods.vintagestory.at/show/mod/39117)

Mod URL: [https://mods.vintagestory.at/show/mod/39117](https://mods.vintagestory.at/show/mod/39117)

A client side mod for VintageStory that finds translocators, ores, treasure and more around you. An XRAY for Translocators!

Requires [Translocator Navigator](../TranslocatorNavigatorMod) 2.2.0 or later. The translocators it finds are recorded in
the Navigator's known translocators, so its routes can use them right away.

## Navigator window or chat

Every search comes in two forms, both with an optional radius in blocks (default 150, `DefaultSearchRadius` in the config):

- `.navtl [radius]` lists the results in the Translocator Navigator's locations window. **Route** plans a route there and
  starts the on-screen guidance; **Copy** puts the coordinates on the clipboard.
- `.listtl [radius]` lists them in chat, nearest last.

3.0.0 renamed the commands (`.findtl` → `.navtl` / `.listtl`) and no longer adds map waypoints: one `/waypoint` command per
result made servers time out. The translocators it finds show on the world map instead, in the Navigator's
**Translocators** layer, with the links between them; right-click the map to navigate there.

The in-game guide (handbook) has a "Translocator Locator" page that explains all of this.

## Commands

| Command | Description |
|---------|-------------|
| `.navtl` / `.listtl` | Finds nearby translocators, green when repaired, red when not, with where each leads when known. |
| `.navtreasure` / `.listtreasure` | Finds nearby treasure, and gears. |
| `.navart` / `.listart` | Finds nearby tapestries, paintings, and chandeliers. |
| `.navchest` / `.listchest` | Finds nearby item containers. |
| `.navsoil` / `.listsoil` | Finds nearby bony soil, and high fertility soil. |
| `.navclay` / `.listclay` | Finds nearby clay. |
| `.navore` / `.listore` | Finds nearby ores, and crystals. |
| `.navbees` / `.listbees` | Finds nearby bees. |
| `.navresin` / `.listresin` | Finds nearby resin. |
| `.navplants` / `.listplants` | Finds nearby mushrooms, reeds, bushes, flowers, and crops. |
| `.navfruit` / `.listfruit` | Finds nearby fruit trees. |
| `.navmarble` / `.listmarble` | Finds nearby marble. |
| `.navcrop` / `.listcrop` | Finds nearby crops. |

More commands can be added in `ModConfig/Nf3tConfig.json`: each entry under `Commands` becomes `.nav` + its `Name` and
`.list` + its `Name` (`"Name": "treasure"` → `.navtreasure`, `.listtreasure`), and finds the blocks of every entry under
`Selectors` that carries its `Keyword`:

```json
{
  "ConfigVersion": 2,
  "Selectors": [
    { "StartsWith": "crop", "Color": "green", "Keywords": ["crop", "plant"] }
  ],
  "Commands": [
    { "Name": "crop", "Description": "Finds nearby crops.", "ClosestOnly": true, "Keyword": "crop" }
  ]
}
```

`ClosestOnly` lists only the nearest block of each name, with how many there are. Configs from before 3.0.0 named the
searches after their old commands (`"Name": "findtreasure"`) and gave selectors an `Icon`; they are updated once, the first
time 3.0.0 loads them (names lose the `find`, icons go, and the crop search is added unless you have one).
