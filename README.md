# DebugPanels

**[Русский](#русский)** · **[English](#english)**

Отдельные файлы: [README_RUS.md](README_RUS.md) · [README_EN.md](README_EN.md)

---

## Русский

Отладочные панели для **The Long Dark** (MelonLoader, IL2CPP). Автор — STRELOK.

Мод добавляет внутриигровые панели для отладки: лут и контейнеры, команды консоли игры, изменение состояния вещи при осмотре. Открыта всегда только одна панель.

### Что умеет

- **F1 — консоль.** История команд, дополнение по Tab, избранное.
- **F2 — лут** на земле вокруг (`debug_loot`).
- **F3 — контейнеры** (`debug_containers`): содержимое контейнеров, осмотр вещей.
- **F4 — прибой** (`debug_beachcombing`).
- **F5 — команды консоли** (`debug_commands`): все команды игры в группах по алфавиту. Enter на группе раскрывает или сворачивает её, Enter на команде — сразу выполняет. Параметры переключаются стрелками ← →. Здесь же команда `add` для добавления предмета.
- **Осмотр вещи:** левый Ctrl понижает состояние на 1%, левый Shift повышает на 1%; если держать клавишу, шаг ускоряется. Удобно проверять маски повреждений на модели и кукле.
- **Пропуск стартовых экранов** — интро можно пропустить.

### Установка

1. Нужен [MelonLoader](https://melonwiki.xyz/) **0.7.4** (IL2CPP), установленный для The Long Dark.
2. Скачай готовый `DebugPanels.dll` — он лежит в корне этого репозитория, рядом с README.
3. Положи файл в папку `Mods` внутри папки игры (игра при этом должна быть закрыта).
4. Запусти игру. В `MelonLoader/Latest.log` должна появиться строка `DebugPanels загружено: F1 — консоль, F2 — лут, F3 — контейнеры, F4 — прибой`.

### Сборка из исходников (для разработчиков)

Раздел нужен, только если ты сам правишь код. Для игры просто скачай готовый `DebugPanels.dll` из корня репозитория.

Понадобятся .NET 6 SDK и установленная The Long Dark с MelonLoader 0.7.4. В папке проекта выполни в PowerShell:

```powershell
dotnet build src/DebugPanels -c Release -p:TLDDir="C:\путь\к\TheLongDark\"
```

В `TLDDir` укажи свою папку с игрой; обратный слеш в конце нужен. Собранный `DebugPanels.dll` появится в `src/DebugPanels/bin/Release/net6.0/` — его кладут в `Mods` игры, как и готовый.

### Что в репозитории

- `src/DebugPanels` — исходный код мода.
- `DebugPanels.dll` — готовая собранная версия мода (кладётся в `Mods` игры).
- `README_RUS.md` — описание на русском.
- `README_EN.md` — описание на английском.

Больше ничего: ни сборок игры, ни её ассетов, ни логов, ни заметок разработки.

---

## English

Debug panels for **The Long Dark** (MelonLoader, IL2CPP). Author: STRELOK.

This mod adds in-game panels for debugging: loot and containers, game console commands, and changing an item's condition while inspecting it. Only one panel is open at a time.

### Features

- **F1 — console.** Command history, Tab completion, favorites.
- **F2 — loot** on the ground around you (`debug_loot`).
- **F3 — containers** (`debug_containers`): container contents and item inspection.
- **F4 — beachcombing** (`debug_beachcombing`).
- **F5 — console commands** (`debug_commands`): every game command, grouped alphabetically. Enter on a group expands or collapses it; Enter on a command runs it immediately. Parameters are switched with the ← → arrow keys. The `add` command for adding an item is here too.
- **Item inspection:** left Ctrl lowers the item's condition by 1%, left Shift raises it by 1%. Holding the key speeds up the step. Handy for testing damage masks on the model and the paper doll.
- **Skip the intro** — the opening screens can be skipped.

### Installation

1. Requires [MelonLoader](https://melonwiki.xyz/) **0.7.4** (IL2CPP) installed for The Long Dark.
2. Download the ready-made `DebugPanels.dll` — it is in the root of this repository, next to the README.
3. Put the file into the `Mods` folder inside the game folder (the game must be closed).
4. Launch the game. `MelonLoader/Latest.log` should contain the mod's startup line: `DebugPanels загружено: F1 — консоль, F2 — лут, F3 — контейнеры, F4 — прибой` (the log message is in Russian).

### Building from source (for developers)

This section is only needed if you modify the code yourself. To play, just download the ready-made `DebugPanels.dll` from the repository root.

You will need the .NET 6 SDK and The Long Dark installed with MelonLoader 0.7.4. In the project folder, run in PowerShell:

```powershell
dotnet build src/DebugPanels -c Release -p:TLDDir="C:\path\to\TheLongDark\"
```

Set `TLDDir` to your game folder; the trailing backslash is required. The built `DebugPanels.dll` will appear in `src/DebugPanels/bin/Release/net6.0/` — copy it to the game's `Mods` folder, the same as the ready-made one.

### Repository contents

- `src/DebugPanels` — mod source code.
- `DebugPanels.dll` — ready-built mod (put into the game's `Mods` folder).
- `README_RUS.md` — this description in Russian.
- `README_EN.md` — this description in English.

Nothing else: no game assemblies, no game assets, no logs, no development notes.
