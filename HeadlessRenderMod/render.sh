#!/usr/bin/env bash
# Renders pictures of a Vintage Story world without the client, a window or a GPU. See README.md.
#   HeadlessRenderMod/render.sh <job.json> [output folder]
#   MODS="path/to/mod path/to/other"   mod folders or folders of mods to load (default: none)
#   VINTAGE_STORY=<folder>             a client install (default: ./vintagestory of this repo)
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[[ $# -ge 1 && -f $1 ]] || { sed -n '2,5s/^# \{0,1\}//p' "${BASH_SOURCE[0]}" >&2; exit 2; }
job="$(realpath "$1")"
out="$(realpath -m "${2:-.}")"
game="$(realpath -m "${VINTAGE_STORY:-$here/../vintagestory}")"

if [[ ! -f $game/VintagestoryServer.dll || ! -f $game/Lib/OpenTK.Graphics.dll || ! -d $game/assets/survival/textures/block ]]; then
  echo "$game is not a client install (the server download has no textures). Set VINTAGE_STORY to yours." >&2
  exit 1
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

dotnet build "$here/HeadlessRenderMod.csproj" -c Release -v quiet --nologo -p:VINTAGE_STORY="$game" >"$work/build.log" 2>&1 \
  || { cat "$work/build.log" >&2; exit 1; }

# One folder with a link to each mod: --addModPath takes a folder of mods
mkdir "$work/mods" "$work/data"
cp -r "$here/bin/Release/Mods/mod" "$work/mods/headlessrender"
n=0
for mod in ${MODS:-}; do
  mod="$(realpath "$mod")"
  n=$((n + 1))
  if [[ -f $mod/modinfo.json || -f $mod ]]; then cp -r "$mod" "$work/mods/$n-$(basename "$mod")"
  else for each in "$mod"/*; do cp -r "$each" "$work/mods/$n-$(basename "$each")"; done; fi
done

# "seed" is the world's, so it goes to the server and not to the mod
seed="$(sed -nE 's/^[[:space:]]*"seed":[[:space:]]*"?([^",]+)"?,?.*/\1/p' "$job" | head -1)"
export HEADLESS_RENDER_JOB="$job" HEADLESS_RENDER_OUT="$out"
log="$work/server.log"
(cd "$game" && timeout "${TIMEOUT:-300}" dotnet VintagestoryServer.dll --dataPath "$work/data" --addModPath "$work/mods" \
  --ip 127.0.0.1 --port "${PORT:-42499}" --withconfig "{ WorldConfig: { Seed: '${seed:-1}' } }" </dev/null) >"$log" 2>&1 || true

# The tool's own log lines, with the lists that follow them
awk '/^[0-9.]+ [0-9:]+ \[/ { on = /\[headlessrender\]/; sub(/^.*\[headlessrender\] /, "") } on' "$log"
grep -q '\[headlessrender\] done' "$log" || { echo "Rendering failed; the end of the server log:" >&2; grep -v '\[headlessrender\]' "$log" | tail -25 >&2; exit 1; }
