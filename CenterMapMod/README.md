# GildedChronicles - Map Sharing (Server)

[![A player holding a map](Screenshots/Main.png)](https://mods.vintagestory.at/nf3tcentermap)

Mod URL: [https://mods.vintagestory.at/nf3tcentermap](https://mods.vintagestory.at/nf3tcentermap)

A small **server-side only** mod that passes on what players share with each other:

- **Places on the map**: a player right-clicks the world map, picks **Show to a player...** and who should see it. That player is asked in
  chat, and their map opens at the spot when they click **Show on map**.
- **Known translocators**: two players exchange their full lists, once both agreed.

Players use it through [Translocator Navigator](../TranslocatorNavigatorMod) 2.3.0 or newer, which is where the menu, the windows and the
commands are ([Showing a place to other players](../TranslocatorNavigatorMod/README.md#showing-a-place-to-other-players),
[Sharing translocators](../TranslocatorNavigatorMod/README.md#sharing-translocators)). Translocator Navigator itself works on any
server; without this mod only the sharing is missing.

## Installing

Put it in the **server's** mod folder. Players don't install it, and players without Translocator Navigator can join as usual. If you
host from your own game, install both mods.

## What it does with the data

- It passes messages on and stores nothing.
- Nobody's map is opened, and no translocator list is sent, unless that player agreed to it.
- Who sent something is taken from the connection, so players can't pretend to be somebody else. Names of places are stripped of
  chat markup and cut to 48 characters.
- Places: one every 5 seconds to the same player (and to everyone). After a player declines, 2 minutes; until then they are also left out
  when that player shows a place to everyone.
- Translocators: a request expires after 2 minutes, and the same player can't be asked again before that.
- A player without Translocator Navigator gets a chat message with the game's own map link instead of a request. Clicking it opens
  the map there and, as always with those links, adds a waypoint.

## Name and mod ID

The mod ID is `nf3tcentermap` because this used to be Center Map, a client mod with the commands `.panmap` and `.panmapshare`. Those
commands are part of Translocator Navigator now. Remove Center Map 1.x from your own game when you use Translocator Navigator 2.3.0
or newer.

It is `"side": "Server"` on purpose, so that its version never has to match anything on the client: see
[Choosing `side`](../NEW_MODS.md#choosing-side-in-modinfojson).
