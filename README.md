# Better CAS

A mod for **The Sims 3** that makes Create-a-Sim faster and easier to use.

*[Lire en français](README.fr.md)*

Current version: **2.2** (25 December 2026). Version 2.2.1 is being tested. What changed: [CHANGELOG.md](CHANGELOG.md).

Better CAS is a fan-made mod. It is not affiliated with or endorsed by Electronic Arts or Maxis.

## What it does

**Catalogs**
- Clothing, hair, makeup and face presets are shown in pages, with the mouse wheel to turn them. Only the page on screen is built.
- You choose how many items per row and how many rows.
- Compact mode: one tile per garment, and a small box with its color swatches.
- Custom content first, and clothes of all ages (teen to elder).
- All clothes in every outfit category (off by default).

**Outfits**
- Up to five outfits per category.
- A hairstyle, a hair color and a makeup of its own for each outfit.
- Several accessories and several makeups of the same type together.
- Copy accessories, hairstyle or makeup to other outfits.
- Work and maternity clothes can be changed.

**Favorites and hidden items**
- A heart on each picture for favorites, with folders and search.
- Right-click an item to hide it. Hide by pack. A window to bring hidden items back.

**Sims**
- Babyborn: babies in Create-a-Sim.
- Mermaid, Alien and PlantSim in the supernatural types.
- Pronouns, attraction and pregnancy choices that count in the game.
- "Edit Sim", "Edit family" and "Sim identity" on the Sims of the world.

**Face sliders**
- Every slider works, past the game's limit of 25 per panel.
- Search, order and rename them. Right-click a slider to make it go further.

**Camera and Create-a-Style**
- A closer camera, finer zoom, and the right mouse button to move the view.
- Rest the mouse on a pattern to see it on the Sim.

A guide in the game explains everything: the round Better CAS button, at the bottom right of Create-a-Sim. The mod is translated into every language of the game.

## Install

You need **MonoPatcher by LazyDuchess**. Better CAS does not load without it.

1. Install MonoPatcher, following its own instructions.
2. Put `BetterCAS.package` in `Documents\Electronic Arts\The Sims 3\Mods\Overrides`. Delete any older copy.
3. Delete the game's cache files: `CASPartCache.package`, `compositorCache.package`, `scriptCache.package` and `simCompositorCache.package`.

The mod is made for game versions 1.67 and 1.69. It works with the base game alone; some choices need their expansion pack.

## Other mods

| Mod | With Better CAS |
|---|---|
| Interface themes (Cloud UI and others) | Works. Better CAS takes the colors of your theme. No patch is needed. |
| Tiny UI Fix (just-harry) | Works. Run its script again after every Better CAS update. |
| NRaas MasterController | Works since 2.2. Its own blacklist does not apply to Better CAS's lists. |
| Ts3Fixes | Works. |
| CmarNYC's XCAS **or** NRaas Expanded Tattoo | Each one works. Do not use both: they add the same tattoo places. |
| Smooth Patch package (LazyDuchess) | Conflict. Use the Smooth Patch in S3SS instead. |
| More Columns (Arro) | Conflict. |
| Store Button | Conflict. |

## Report a bug

First try the game with only Better CAS and MonoPatcher. If the bug is gone, another mod is in conflict.

Then open an issue with:

1. What you did and what happened.
2. Your game version.
3. The `BetterCAS_Errors` file from `Documents\Electronic Arts\The Sims 3`, if there is one.
4. A screenshot, if it is something you can see.

These files can hold the names of your Sims and folders: read them before you post them.

## Build it yourself

Everything in the package is in this repository. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Permissions

The code is public, but please ask first: no modified version may be shared, and nothing reused in another mod, without the agreement of SulSulJB (by email or on Discord). See [LICENSE.md](LICENSE.md).

## Credits

- Better CAS is made by SulSulJB (Jojobou).
- The color swatches come from the CAS Swatches mod, made by DuskCat24 and included with their permission.
- MonoPatcher is made by LazyDuchess. It is required and not included.
- Thank you to the players who test the mod and report bugs.

This mod is AI-assisted: SulSulJB designs it, directs it and tests it in the game. Part of the code, layouts and tools was written with Claude, an AI assistant made by Anthropic.
