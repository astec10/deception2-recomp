# Kagero HD Millennia

A fork of [Danny Welch's Kagero: Deception II PC port](https://github.com/dannyowelch/deception2-recomp), built with [RecompOne](https://github.com/BlackLabelHQ/RecompOne) and Verdite Core. The target disc is the North American retail release, `SLUS-00677`.

Development proceeds from the smallest changes to the larger engine work. See the [implementation roadmap and validation record](docs/KAGERO-HD-ROADMAP.md) for the fork's current scope and remaining work.

## Features

- Native Windows and Linux
- Full analog gamepad support
- Keyboard and mouse look
- Separate walk and menu controls
- Fully remappable controls
- Memory card backup and restore
- Adjustable render scale
- Windowed, fullscreen, and borderless options
- Anisotropic filtering and mipmaps
- Optional 24-bit colour and texture/video smoothing; see [image quality and limitations](docs/IMAGE-QUALITY.md)
- Optional side art on a 16:9 frame
- High-detail textures for walls and doors
- Named OpenGL backend choices, with the active backend displayed
- Audio output selection, with a system-default fallback after restart
- Portuguese translations for host settings and Kagero's graphics options
- Optional frame/CPU/GPU/audio diagnostics, local JSON/CSV export and persistent failure reports; see [diagnostics](docs/DIAGNOSTICS.md)

## Status

The fork is in development on `kagero-hd/integration`. The launcher accepts `SLUS-00677` and refuses Tecmo's Deception, the Kagero demo (`SLUS-90041`), and both King's Field serials. The repository contains Kagero's mapped overlays. Local tests have reached the introduction with the privately supplied PT-BR R09 disc; a full campaign has not been validated.

Rendering currently uses OpenGL 4.5, 3.3 or 2.1. Vulkan and Direct3D are roadmap items. The 16:9 option adds artwork around the 4:3 game image. The fork currently retains the upstream icon artwork.

The launcher's title is **Kagero HD Millennia**, and update notices refer to [this fork's releases](https://github.com/astec10/deception2-recomp/releases). No fork release has been published yet.

## Requirements

Your own dump of the North American retail disc (`SLUS-00677`), as cue/bin or CHD v5, and the [.NET 10 SDK](https://dotnet.microsoft.com/download) - only needed to build. No game data, BIOS, or assets are included.

## Building and running

The distributable launcher builds without a disc:

```bash
dotnet build Deception2.Launcher/Deception2.Launcher.csproj -c Release
dotnet run --project Deception2.Launcher/Deception2.Launcher.csproj -c Release
```

It asks for the player's disc and compiles the game locally on first launch. Windows data lives in `%LOCALAPPDATA%\KageroHDMillennia`; Linux uses `$XDG_DATA_HOME/kagero-hd-millennia` or `~/.local/share/kagero-hd-millennia`. `KAGEROHDMILLENNIA_DATA` selects an isolated data directory. Existing Deception2 player files are copied only where the destination is absent; source files remain intact. An explicit data override disables this migration.

For development against generated source:

Point `cue` in `config/deception.json/Deception.json` at your disc, then from the repository root:

```bash
dotnet run --project tools/RecompOne/RecompOne.Recompiler -c Release -- config/deception.json/Deception.json
dotnet build Deception.csproj -c Release
dotnet run --project Deception.csproj -c Release
```

To play, set `CdPath` in `settings.json`, or choose the file when the game asks. Settings are described in [docs/CONFIG.md](docs/CONFIG.md). A new version keeps your memory cards and settings. System > Memory Cards can back them up. The developer entry point uses the current working directory; the launcher manages the per-user paths above.

## Credits

This project is MIT, Copyright (c) 2026 Danny Welch. See [LICENSE](LICENSE).

[RecompOne](https://github.com/BlackLabelHQ/RecompOne) is MIT, Copyright (c) 2026 flaffy. Verdite Core (`tools/verdite-core`) is MIT, Copyright (c) 2026 Voicedrew11.

This project is not affiliated with Tecmo or Koei Tecmo.
