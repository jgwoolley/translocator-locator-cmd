# Nf3t - Translocator Sharing (Server)

A server-side only mod that lets players exchange the translocators they know, once both agree.

- **On the server:** this mod.
- **On the players' computers:** [Translocator Navigator](../TranslocatorNavigatorMod) 2.3.0 or newer, which has the
  `.tlshare` commands (see its README). Players without it can join as usual, they just can't share.

To share in a world you open to others yourself (LAN or an invited friend), install both mods on your own computer.

The mod passes requests, answers and lists between two players and stores nothing. It only passes on a list if one of the two
players asked and the other accepted, once in each direction. A request expires after 2 minutes, and the same player can't be
asked again by the same player before that.

It has no commands and no settings.
