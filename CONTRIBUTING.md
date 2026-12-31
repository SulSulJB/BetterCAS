# Building and changing Better CAS

Build it and change it for your own game as you like. Ask first before you share a modified version: see [LICENSE.md](LICENSE.md).

## What you need

- Windows with the .NET SDK.
- Python 3.
- These DLLs, in `src/References`. They are not in this repository and must never be added to it:
  - from MonoPatcher: `MonoPatcher.dll`;
  - from your own game: `SimIFace.dll`, `UI.dll`, `Sims3GameplaySystems.dll`, `Sims3GameplayObjects.dll`, `Sims3Metadata.dll` and `Sims3StoreObjects.dll`.

## Build

1. Compile the script:

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\build_win.ps1
   ```

   Visual Studio works too, with `BetterCAS.sln`.

2. Make the package:

   ```powershell
   python tools\build_package.py
   ```

`BetterCAS.package` is written in the root folder. Put it in `Mods\Overrides`.

## Where things are

| Folder | Contents |
|---|---|
| `src/` | The C# code. Each file starts with a comment that says what it does. |
| `resources/package.json` | The list of what goes into the package. |
| `resources/strings/` | The texts, one file per language. |
| `resources/layouts/` | The windows Better CAS adds. |
| `resources/icons/` | Its pictures. |
| `resources/camera/` | The Create-a-Sim camera settings. |
| `resources/babyborn/` | The baby's cushion and movements, as the game reads them. |
| `tools/` | The build scripts, and `layout_blocks.py`, to run on a layout you changed. |

Good places to start reading:

| File | What it does |
|---|---|
| `MainClass.cs` | Starts everything. |
| `CASClothingCategoryPatch.cs`, `CASHair.cs`, `CASMakeup.cs` | The three big catalogs. |
| `BetterCASFacePanels.cs`, `BetterCASSliders.cs` | The face. |
| `BetterCASBasics.cs` | "Name, age and gender". |
| `BetterCASOptions.cs`, `BetterCASSettings.cs` | The options and where they are kept. |
| `BetterCASUiDelta.cs` | What changes in the game's own screens. |

## Translate

Open `resources/strings/<Language>.json` and change the text on the right. Keep the names on the left, and the marks such as `[0]`.

A new text goes into `English.json` first. A language that does not have it shows the English one.

## Rules of the code

- **C# for .NET 2.0**: no LINQ. The game's own `mscorlib` is smaller than the real one: `System.IO.File`, `Directory` and `Path` compile but do not exist in the game.
- **Pixels go through `BCScale`**, so the windows follow Tiny UI Fix.
- **No fixed colors.** Windows and buttons are borrowed from the game, so they follow the player's interface theme.
- **Another mod must never be required.** Without it, nothing may change.
- **Never let an error out** of an event of the game: catch it and write it with `BetterCASLog.Error`.
- Do not add files of the game, or meshes, textures and code of other creators.

Every change must be tried in the game before it is released.
