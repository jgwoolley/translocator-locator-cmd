# Headless render

Takes pictures of mod blocks in a real, generated world without the game client, a login, a window or a GPU. A development tool,
not a mod for players: it isn't packaged by `build.sh`, has no ModDB page and isn't in `Nf3tMods.sln`.

![Three statues in a generated world](examples/statues.jpg)

```
VINTAGE_STORY=/path/to/your/client MODS="StatueMod/bin/Release/Mods/mod" \
  HeadlessRenderMod/render.sh HeadlessRenderMod/examples/statues.json out/
```

It takes about 40 seconds, nearly all of it the server starting; each picture is about a second. The same job gives the
same picture, pixel for pixel.

## Needs

* **Your own client install** (default `./vintagestory`). The dedicated server that `build.sh` downloads has no textures and no
  `OpenTK.Graphics.dll`. The script doesn't download the client.
* The .NET 10 SDK, and Linux with Mesa's EGL (`libegl1`, `libgl1-mesa-dri` on Ubuntu).
* `MODS`: built mod folders, content mods, or folders of them, separated by spaces (so no spaces in the paths).

`PORT` (default 42499, on 127.0.0.1 only) has to differ between runs at the same time. `TIMEOUT` is in seconds (default 300).

## Job file

See [examples](examples). `RenderJob.cs` has every field; unknown ones are an error.

| Field | Default | |
| --- | --- | --- |
| `seed` | `"1"` | The world's seed. On a line of its own (the script reads it). |
| `width`, `height` | 1600, 900 | |
| `center` | `[0, 0]` | Blocks east and south of the spawn. |
| `radius` | 72 | How much of the world is drawn. |
| `clearRadius` | 0 | Removes plants and trees around the centre. |
| `days` | 0 | Added to 1 May, when a world starts. |
| `place` | | `block`, `at` (`[east, south]` or `[east, up, south]`, from the ground) and `blockEntity`: values merged into what the block entity saves. `{ "$stack": "game:stick" }` is an item stack. |
| `shots` | | `output`, `target` (`[east, up, south]`), `yaw` (0: camera south of the target, 90: east), `pitch`, `distance`, `fov`, `hour`, `gamma`. |

## How it works

`render.sh` starts the dedicated server with this mod, an empty data folder and the job. The server generates the world and has
the blocks, light and calendar. The mod then:

1. meshes the surroundings (`Scene.cs`). Shapes go through the engine's own `ShapeTesselator` (`EngineTesselator.cs`);
2. lets block entities draw themselves (`ClientStandIn.cs`): `OnTesselation` is called with a stand-in for `ICoreClientAPI`, so
   client code such as `StatueMesh.cs` runs as it is, with nothing in this folder knowing about statues;
3. draws it with the game's shader files into an offscreen buffer (`SceneRenderer.cs`, `EglContext.cs`).

The client (`ClientMain`) never runs. `ShapeTesselator` isn't part of the modding API, so a game update can break this.

## Limits

* Not drawn: entities, clouds, particles, ambient occlusion, bloom, item displays, and anything drawn by an `IRenderer`
  (the animated blocks of Entropy Rift). GUIs and the map aren't possible this way.
* Approximations: light colors, brightness (`gamma`), ambient light, fog, smooth lighting, crossed-plane plants, and water (a flat
  surface). Dusk and night come out too dark. None of it has been compared with a screenshot of the real game yet.
* The first variant of a random texture or shape is always used, and a shape gets one plant tint, not one per element.
* Some of the game's own block entities can't draw themselves yet (doors, chests, shelves, ground storage, some chiseled blocks...) and
  show their plain shape or a "?" cube. Every run lists them, with the client API calls that aren't covered.
