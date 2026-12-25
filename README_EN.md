# DebugPanels

[Русский](README_RUS.md) | **English**

Debug panels for **The Long Dark** (MelonLoader, IL2CPP). Author: STRELOK.

This mod adds in-game panels for debugging: loot and containers, game console commands, and changing an item's condition while inspecting it. Only one panel is open at a time.

> **Auto-updates:** this mod can update itself through the [STRELOKmodsAutoUpdater](https://github.com/StrelokOfficial/STRELOKmodsAutoUpdater) plugin. Install the plugin once into the `Plugins` folder (not `Mods`); on every game launch it checks fresh GitHub releases of STRELOK mods and replaces the installed dll with the new one, keeping the old version as a backup. See the plugin README for installation and details.

## Features

- **F1 — console.** Command history, Tab completion, favorites.
- **F2 — loot** on the ground around you (`debug_loot`).
- **F3 — containers** (`debug_containers`): container contents and item inspection.
- **F4 — beachcombing** (`debug_beachcombing`).
- **F5 — console commands** (`debug_commands`): every game command, grouped alphabetically. Enter on a group expands or collapses it; Enter on a command runs it immediately. Parameters are switched with the ← → arrow keys. The `add` command for adding an item is here too. The selected row stays put after a scene change.
- **`travel` — move to another location** through the game's regular scene transition (F1 or F5): regions, transition zones, track sections and interiors. The current location is saved and previously visited ones are restored. In F5 the list works like `scene`: “Regions” and “Interiors” grouped by region; an interior opens with one key press — through its region's real entrance, automatically.
- **Item inspection:** left Ctrl lowers the item's condition by 1%, left Shift raises it by 1%. Holding the key speeds up the step. Handy for testing damage masks on the model and the paper doll.
- **Skip the intro** — the opening screens can be skipped.

## Installation

1. Requires [MelonLoader](https://melonwiki.xyz/) **0.7.5** (IL2CPP) installed for The Long Dark.
2. Download the ready-made `DebugPanels.dll` from the [Releases](https://github.com/StrelokOfficial/DebugPanels/releases) section — the file is attached to release `v0.1.1` (under “Assets”).
3. Put the file into the `Mods` folder inside the game folder (the game must be closed).
4. Launch the game. `MelonLoader/Latest.log` should contain the mod's startup line: `DebugPanels загружено: F1 — консоль, F2 — лут, F3 — контейнеры, F4 — прибой` (the log message is in Russian).

## Building from source (for developers)

This section is only needed if you modify the code yourself. To play, just download the ready-made `DebugPanels.dll` from the [Releases](https://github.com/StrelokOfficial/DebugPanels/releases) section.

You will need the .NET 6 SDK and The Long Dark installed with MelonLoader 0.7.5. In the project folder, run in PowerShell:

```powershell
dotnet build src/DebugPanels -c Release -p:TLDDir="C:\path\to\TheLongDark\"
```

Set `TLDDir` to your game folder; the trailing backslash is required. The built `DebugPanels.dll` will appear in `src/DebugPanels/bin/Release/net6.0/` — copy it to the game's `Mods` folder, the same as the ready-made one.

## Repository contents

- `src/DebugPanels` — mod source code.
- `README_RUS.md` — this description in Russian.
- `README_EN.md` — this description in English.

The ready-made `DebugPanels.dll` is not stored in the repository; download it from [Releases](https://github.com/StrelokOfficial/DebugPanels/releases) — the file is attached to release `v0.1.1`. Nothing else is here: no game assemblies, no game assets, no logs, no development notes.
