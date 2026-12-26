# Skywatch

[![CI](https://github.com/AlexSkylark/Skywatch/actions/workflows/ci.yml/badge.svg)](https://github.com/AlexSkylark/Skywatch/actions/workflows/ci.yml)
![KSP 1.12.5](https://img.shields.io/badge/KSP-1.12.5-brightgreen)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**You can't fly to what you haven't found.**

Skywatch is a mod for **Kerbal Space Program 1.12.5** that hides the solar system and makes you discover it. In Career
and Science games most of the sky starts unknown: you survey it from a new Observatory at the Space Center, observe
what turns up, and study it until you know enough to send a mission there.

It is a spiritual successor to [ResearchBodies](https://github.com/JPLRepo/ResearchBodies), built from the ground up, and it
works with the stock system and with planet packs.

> **Latest release:** [v0.1.2](https://github.com/AlexSkylark/Skywatch/releases/latest), with fixes for v0.1 "Galileo", the first public release.
>
> **Download:** [SpaceDock](https://spacedock.info/mod/5032/Skywatch) | [GitHub](https://github.com/AlexSkylark/Skywatch/releases/latest) &nbsp;·&nbsp; **Discussion:** [KSP forum thread](https://forum.kerbalspaceprogram.com/topic/232411-112x-skywatch-01-galileo-discover-the-solar-system-from-a-ksc-observatory/)

## Features

- **A sky to uncover.** At the start you know the star, your home world and its most prominent moon. Everything else
  is out there waiting.
- **Discovery in three steps.** Each one tells you more:

  | Step | What you do | What you get |
  |---|---|---|
  | **Resolved** | Survey the surroundings or a sector of the sky | A name and an orbit |
  | **Surveyed** | Observe the body | The world on your map, and its observation profile |
  | **Characterized** | Study it | A target you can fly to |

- **An Observatory at the KSC.** A new building with three levels. Higher levels see fainter bodies, confirm more
  objects per survey and work faster, and unlock the sky in eight sectors.
- **A sky that moves.** Brightness changes as planets travel. A body too faint today may be within reach at its next
  closest approach, and the Observatory tells you when that is.
- **Clues, not dice rolls in the dark.** Survey reports hint at faint signals and unseen companions, so you know where
  to look next.
- **Science that counts.** Discoveries pay science and reputation, and each body gets its own observing campaign in
  the R&D archive.
- **No spoilers.** Hidden bodies stay out of the Tracking Station, the map view, the science archive and new
  contracts.
- **Planet pack friendly.** Nothing is hard-coded to the stock bodies, and the top Observatory level adjusts to reach
  everything in the system you installed.
- **Safe for existing saves.** A body one of your vessels is already visiting is revealed automatically.
- **Tunable.** Costs, rewards, durations and Observatory levels live in one config file that
  [ModuleManager](https://github.com/sarbian/ModuleManager) can patch.

Sandbox games start with everything visible.

## Installation

Download the latest zip from [SpaceDock](https://spacedock.info/mod/5032/Skywatch) or the [GitHub releases page](https://github.com/AlexSkylark/Skywatch/releases/latest), then:

1. Install [HarmonyKSP](https://github.com/KSPModdingLibs/HarmonyKSP) (required).
2. Copy the `GameData/Skywatch` folder from the zip into your KSP `GameData` folder. If you had a beta, delete its
   `GameData/Skywatch` first; your saves keep working.

### Compatibility

| Mod | Status |
|---|---|
| Kopernicus and planet packs | Supported |
| Contract Configurator | Supported (optional): its contracts about undiscovered bodies are not offered, and withdrawn if already in the save |
| ModuleManager | Optional, for patching the settings |
| Astrogator | Supported (optional): it does not list transfers to undiscovered bodies. A body gets its row when Astrogator next rebuilds its list after the discovery (reopen its window or change target) |
| Principia | Supported (optional): the orbit of an undiscovered body is not plotted, and the reference frame selectors do not list undiscovered bodies (a planet stays in the list while one of its moons is known). Limits: a hidden body that is already the selected frame still shows its name in the selector's title, and the buttons of a known body's Lagrange frames name the body it orbits |
| Bureaucracy | Supported (optional): in Career, with its option to handle KSC upgrades on, the Observatory's levels are construction projects paid by the monthly budget, like the other KSC buildings. With its option to handle science on, the science of discoveries goes through its research queue. Requires Bureaucracy's own dependencies, including FlightTracker |
| Parallax Continued | Supported (optional): the Observatory's lawn gets the same ground as the rest of the KSC |
| Kerbal Konstructs | Supported (optional): the three Observatory models can be placed as statics (category "Observatory"); these are scenery only |
| ResearchBodies | **Not compatible.** Skywatch stays off while it is installed |

### Uninstalling

Delete `GameData/Skywatch`. As with any mod, back up your save first.

## Documentation

- [Player guide](https://github.com/AlexSkylark/Skywatch/wiki): how discovery works
- [Settings reference](docs/settings.md): every number you can change
- [Translating Skywatch](docs/translating.md): how the language files work, and a glossary
- [Changelog](CHANGELOG.md)
- [Roadmap](docs/roadmap.md): the full design

In game, the KSPedia has a Skywatch page.

## Translations

Skywatch speaks English, Spanish (`es-es`), French (`fr-fr`) and Brazilian Portuguese (`pt-br`): the window, the building
menu, the reports and the messages follow the language the game runs in. **The Spanish, French and Portuguese texts were
made with AI.** A native speaker has reviewed the Portuguese; the Spanish and French have not been reviewed yet. If you speak
one of these languages, corrections are very welcome: open an [issue](https://github.com/AlexSkylark/Skywatch/issues) or a pull request with the changed file (see
[docs/translating.md](docs/translating.md)). The KSPedia pages and the documents in `docs/` stay in English for now.

Other languages need a font that covers their letters before they can be added: Russian, Japanese and Chinese are planned
but wait for that. Languages the game has but Skywatch does not (such as German and Italian) show English.

## Roadmap

Finding worlds is only the beginning. Versions are named after the instruments and people that changed how we see the
sky.

### Chapter 1: Find your solar system

- **v0.1 "Galileo"** *(released)*: the Observatory, sky surveys, and the full path from unknown to ready for flight.
- **v0.2 "Hubble"**: build your own discovery telescopes and put them in orbit, or send them to another planet to scout
  its surroundings. Several instruments can work together.
- **v0.3 "Pioneer"**: discovery contracts worth taking, deeper career progression and more difficulty settings.

At the end of this chapter, Skywatch covers the core experience of ResearchBodies.

### Chapter 2: Look beyond

- **v0.4 "Kepler"**: deep sky observation. Chart regions of the sky, chase strange readings and find out what they
  are.
- **v0.5 "VLA"**: ground observatories you can build as bases.
- **v0.6 "Gaia"**: more to find, more kinds of stars, a full-screen Observatory with a sky map, and discovery in other
  star systems.

### Chapter 3: Better together

- **v0.7 "Magellan"**: deeper intel on the worlds you know, working alongside SCANsat.
- **v0.8**: CactEye optics as Skywatch telescopes, and tuning for popular planet packs.
- **v0.9 and later**: polish.

Plans can change with feedback. Asteroids and comets are left to the stock game.

## Building from source

You need a KSP 1.12.5 install kept for development, with HarmonyKSP in it, the .NET 8 SDK, and Git for Windows to run
the scripts in `tools/`.

```powershell
setx KSP_ROOT "D:\path\to\KSP-Dev"        # then reopen the terminal and the IDE
cmd /c mklink /J "%KSP_ROOT%\GameData\Skywatch" "%CD%\GameData\Skywatch"
dotnet build Skywatch.sln
dotnet test tests\Skywatch.Core.Tests
```

Run the `mklink` line from the repository folder: it links the mod into the development install. When the game starts,
`KSP.log` should show `[Skywatch] Skywatch ... loaded`.

- Close KSP before building, since it locks the DLL. To build without copying it, add
  `-p:KSPBT_CopyDLLsToPluginFolder=false`.
- If KSPBuildTools picks the wrong KSP install, `KSP_ROOT` is not set in the terminal or IDE you are using.
- Debug builds have a development window on **Ctrl+Alt+W**.
- The wiki is generated from the KSPedia texts by `python tools/build-wiki.py`, into a clone of the wiki next to the
  repository; it needs [resvg](https://github.com/linebender/resvg/releases) for the pictures, in `tools/bin` or on the PATH.

```
src/Skywatch.Core/         game rules, with no KSP or Unity references
src/Skywatch/              KSP layer (scenario, addons, Harmony patches, UI) → Skywatch.dll
tests/Skywatch.Core.Tests/ unit tests for the rules
GameData/Skywatch/         mod content (Plugins/ is generated by the build)
tools/                     scripts that build the font and KSPedia bundles and the wiki
docs/                      settings reference, translating guide and roadmap
```

## Contributing

Bug reports and suggestions are welcome in the [issues](https://github.com/AlexSkylark/Skywatch/issues) or in the
[forum thread](https://forum.kerbalspaceprogram.com/topic/232411-112x-skywatch-01-galileo-discover-the-solar-system-from-a-ksc-observatory/). For a bug,
please attach `KSP.log` and list your installed mods.

Pull requests are welcome too: see [CONTRIBUTING.md](CONTRIBUTING.md) for the design rules, the code rules and how
to test a change.

## Thanks

- **[simon56modder](https://github.com/simon56modder)**, who created
  [ResearchBodies](https://github.com/JPLRepo/ResearchBodies), and **[JPLRepo](https://github.com/JPLRepo)**, who carried it on
  for years. It made finding the planets part of the game, and it was a major inspiration for this mod.
- **[R-T-B](https://github.com/R-T-B)**, for all the wonderful support and testing, and for the work behind the Astrogator,
  Principia and Bureaucracy compatibility.
- **[GER_Space](https://github.com/GER-Space)**, for helping with the models of the Observatory.

## Credits and license

Skywatch's code is released under the [MIT License](LICENSE). The art and fonts below have licenses of their own.

The Observatory's models and textures were made by **[Christian Bronk](https://github.com/GER-Space)** and are licensed under
[CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)
([`GameData/Skywatch/Observatory`](GameData/Skywatch/Observatory)).

The fonts EB Garamond, Michroma, Nunito and Saira are distributed under the SIL Open Font License; their license
texts are in [`GameData/Skywatch/Fonts`](GameData/Skywatch/Fonts) and, for EB Garamond,
[`GameData/Skywatch/KSPedia`](GameData/Skywatch/KSPedia).

The photographic plate on the KSPedia page "What a survey finds" is William Pickering's plate B02312 (Harvard College
Observatory), from Wikimedia Commons under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), cropped, inverted
and toned. The other KSPedia pictures are in the public domain or CC0. These pictures are not covered by the MIT License.

Skywatch is an independent project and is not affiliated with ResearchBodies.
