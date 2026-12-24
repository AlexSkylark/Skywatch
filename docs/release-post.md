# Skywatch 0.1 "Galileo": release texts

Texts for the KSP forum thread, the SpaceDock page and the GitHub release. The order of publication is GitHub, SpaceDock,
forum, because each one links to the one before. Replace `<SPACEDOCK LINK>` when the SpaceDock page exists.

## Forum thread

- **Section:** KSP1 Mod Releases (Add-on Releases).
- **Title:** `[1.12.x] Skywatch 0.1 "Galileo" - discover the solar system from a KSC Observatory`
- The forum wants the license and the link to the source in the post; both are at the end of the text.

---

**You can't fly to what you haven't found.**

Skywatch hides the solar system and makes you discover it. In Career and Science games most of the sky starts unknown:
you know your star, your home world and its most prominent moon. A new **Observatory** at the Space Center surveys the
sky, you observe what turns up and study it until you know enough to send a mission there.

![The Observatory at level 3](https://raw.githubusercontent.com/AlexSkylark/Skywatch/main/docs/images/observatory-level3.jpg)

**Download:** [SpaceDock](<SPACEDOCK LINK>) | [GitHub](https://github.com/AlexSkylark/Skywatch/releases/latest)

**What is in 0.1**
- Discovery in three steps: **Resolved** (a name and an orbit), **Surveyed** (the world on your map and its observation
  profile) and **Characterized** (a target you can fly to).
- An Observatory with three levels, each with its own building: higher levels see fainter bodies, confirm more objects per
  survey, work faster and unlock the sky in eight sectors.
- A sky that moves: a body too faint today may be within reach at its next closest approach, and the Observatory tells you
  when.
- Survey reports with clues about faint signals and unseen companions.
- Science and reputation for discoveries, and an observing campaign per body in the R&D archive.
- No spoilers: hidden bodies stay out of the Tracking Station, the map view, the science archive and new contracts.
- Works with the stock system and with planet packs; nothing is tied to the stock bodies.
- Options per save in the difficulty settings, and every number in one config file that ModuleManager can patch.
- KSPedia pages that explain how it works.

The same system at the start of a career and with everything found:
![The map at the start and at the end](https://raw.githubusercontent.com/AlexSkylark/Skywatch/main/docs/images/map-before-after.jpg)

The first find, and the sky by sectors:
![The first survey report](https://raw.githubusercontent.com/AlexSkylark/Skywatch/main/docs/images/window-first-find.jpg)
![The sky by sectors](https://raw.githubusercontent.com/AlexSkylark/Skywatch/main/docs/images/window-sky.jpg)

The Observatory's three levels:
![The three levels](https://raw.githubusercontent.com/AlexSkylark/Skywatch/main/docs/images/observatory-levels.jpg)

**Requirements**
- KSP 1.12.5
- [HarmonyKSP](https://github.com/KSPModdingLibs/HarmonyKSP)
- Optional: ModuleManager, to patch the settings

**Other mods**
- Supported: Kopernicus and planet packs, Contract Configurator, Astrogator, Principia, Bureaucracy
  ([details and limits](https://github.com/AlexSkylark/Skywatch#compatibility)).
- **Not compatible:** ResearchBodies. Skywatch stays off while it is installed.

**Install:** install HarmonyKSP, then copy `GameData/Skywatch` from the zip into your `GameData` folder. If you had a beta,
delete its folder first; your saves keep working.
**Uninstall:** delete `GameData/Skywatch`. Back up your save first, as with any mod.

**Please note**
- The Observatory's icons are placeholders in this release.
- Prices, rewards and reach numbers are provisional and will be tuned with your feedback.
- The Spanish, French and Brazilian Portuguese texts were made with AI, and only the Portuguese has been reviewed by a native
  speaker. If you speak one of these languages, corrections are very welcome as an issue or a pull request.

**Links**
- [Player guide](https://github.com/AlexSkylark/Skywatch/wiki)
- [Settings reference](https://github.com/AlexSkylark/Skywatch/blob/main/docs/settings.md)
- [Roadmap](https://github.com/AlexSkylark/Skywatch#roadmap)
- [Bugs and suggestions](https://github.com/AlexSkylark/Skywatch/issues): please attach `KSP.log` and list your mods.

**Source:** https://github.com/AlexSkylark/Skywatch
**License:** [MIT](https://github.com/AlexSkylark/Skywatch/blob/main/LICENSE) for the code. The Observatory's models
and textures are by GER_Space, under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/). The fonts are
under the SIL Open Font License, and one KSPedia picture is under CC BY 4.0 (credits in the README).

Thanks to GER_Space for the Observatory's models, to the authors of ResearchBodies for the idea that inspired this mod, and to the beta testers, in particular R-T-B for
the Astrogator, Principia and Bureaucracy support. Skywatch is an independent project and is not affiliated with
ResearchBodies.

---

## SpaceDock page

- **Name:** Skywatch
- **Short description:** Hide the solar system and discover it from an Observatory at the Space Center.
- **License:** Code: MIT. Observatory models: CC BY-NC-SA 4.0
- **Mod version:** 0.1.0
- **Game version:** 1.12.5
- **File:** `dist/Skywatch-0.1.0.zip`, the same file as the GitHub release.
- **Source code:** https://github.com/AlexSkylark/Skywatch
- **Links:** the forum thread, once it exists.
- **Header picture:** `docs/images/header.jpg`.
- **CKAN:** either tick the box here, or send `tools/ckan/Skywatch.netkan` as a pull request to KSP-CKAN/NetKAN. Not both.
- **Description:** the forum text (it is Markdown), without the *Download* line.

## GitHub release

- **Tag:** `v0.1.0`, not a pre-release. **Title:** Skywatch 0.1.0 "Galileo"

---

The first public release. **You can't fly to what you haven't found:** Skywatch hides the solar system and makes you
discover it from an Observatory at the Space Center.

What it does is in the [README](https://github.com/AlexSkylark/Skywatch#readme), how to play is in the
[player guide](https://github.com/AlexSkylark/Skywatch/wiki), and the full list is in the
[changelog](https://github.com/AlexSkylark/Skywatch/blob/main/CHANGELOG.md).

**Since beta 3:** new versions of the Observatory's three models. The levels now grow on one site plan: the large dome and its
control building at level 1, a radio dish and a workshop at level 2, and a second dome, a second dish, an antenna mast and a
laboratory at level 3. Models by GER_Space, under CC BY-NC-SA 4.0. Saves from the betas keep working.

**Requirements:** KSP 1.12.5 and [HarmonyKSP](https://github.com/KSPModdingLibs/HarmonyKSP). ModuleManager is optional.
**Not compatible with ResearchBodies.**

**Install:** install HarmonyKSP, download `Skywatch-0.1.0.zip` below and copy its `GameData/Skywatch` folder into your
`GameData` folder (delete the folder of an earlier beta first).

**Known limits:** the Observatory's icons are placeholders, and prices, rewards and reach numbers are provisional.
