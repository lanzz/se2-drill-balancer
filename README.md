# SE2DrillBalancer

Space Engineers 2 prototype plugin: when a mining ship's cargo is full, its drills share their ore
evenly, so no drill fills up while others still have room.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

1. Unzip anywhere.
2. Double-click `launch.cmd`. It finds Space Engineers 2 through Steam and starts it with the plugin.
   If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell.
3. Load a single player world and drill with a ship that has several drills connected by conveyors.
   Once its cargo is full, open the terminal's inventory view: the drills fill up evenly.

Prefer starting from Steam? Add this to the game's Launch Options instead:
`-plugins:"C:\full\path\to\SE2DrillBalancer.dll"`

## What it does

- **Cargo first, as always.** Drills keep pushing ore into cargo containers, connectors and other
  inventories exactly as in the normal game.
- **Then the drills share.** Ore that no longer fits anywhere else is evened out between the drills,
  by how full they are in percent, so large and small drills fill up together. Differences of up to
  1% are left alone, less as a drill gets close to full, and a full drill always shares while
  another has room. Ore moves in whole kilograms only, so up to about 1 kg can stay free in a drill.
- **As soon as cargo has room again**, the normal push empties the drills as before.
- **Conveyors and sorters are respected.** Ore only moves between drills the conveyors connect.
- **The whole ship counts,** including drills on pistons, rotors and hinges, but not ships or
  stations docked through a connector.
- **Drills that are off, broken or without power are left out.**

## Keys

None: it is always on.

## Known limits

- Single player only: it does nothing in a world started with `-enableMultiplayer`.
- A drill that is switched back on gets its share once the other drills mine again, not right away.
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\DrillBalancer\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
`package.ps1` makes the shareable zip in `dist\`.
