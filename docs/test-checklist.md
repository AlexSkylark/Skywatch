# In-game test checklist

What unit tests cannot cover. Run the automated part first; the manual part is only what needs a real mouse, eyes or
judgement. Anything mechanical that no scenario covers yet is listed under "Not covered yet", not as a manual step.
A new feature adds its mechanical checks to a scenario in `src/Skywatch.TestDriver`.

## 1. Automated

Run with KSP closed, and do not touch the game window while a scenario runs (leaving a scene breaks it).
Results, screenshots and logs: `.autotest/<scenario>/`. A run fails on a failed check, a `[SELFTEST] FAIL`, or a
Skywatch warning, error or exception.

| Command | Covers |
|---|---|
| `dotnet test tests/Skywatch.Core.Tests` | game rules |
| `bash tools/check-release.sh` | no Debug-only code in the Release DLL |
| `bash tools/autotest.sh checklist` | defaults and Reset to defaults, saved states (scene change, main menu, saves without Skywatch data, old dev saves), each visible state in the Tracking Station, Space Center and Flight, focus rules, moon caps, vessel rule, Observatory button and catalog, UI scale position, window hidden by building screens, contracts after some days. Debug only; works on copies of `skywatch-career-early` and `skywatch-sandbox` |
| `bash tools/autotest.sh survey` | cost, alarm, cancel, failed roll, discovery, quickload and reload, completion in other scenes, Science, Sandbox |
| `bash tools/autotest.sh observe` | Observe and Study: cost, duration, reports, observing campaign, gating, too faint, closest approach, stopped activities |
| `bash tools/autotest.sh flight` | completion in flight, message app, targeting before and after the Study |
| `bash tools/autotest.sh layout` | window states at UI scales 80–140%; `result.txt` lists texts that do not fit on one line (only report paragraphs expected) |
| `bash tools/autotest.sh contracts` | contract filter: refusals, removals without trace, accepted contracts, saved offers, Study report line |
| `bash tools/autotest.sh planets` | discovery and contract filter with a planet pack (setup below) |

Before a release, also run `survey`, `observe` and `contracts` with `--release`.

After a run, or after playing: `bash tools/lastlog.sh` shows `Skywatch 0.0.1.0 loaded`, eleven `Patched` lines,
no `Patch not installed` and no Skywatch errors.

## 2. Manual

### Tracking Station, with the mouse
New Career game; the DevWindow (Ctrl+Alt+W) sets Duna's state.
- [ ] Duna **R**: clicking its orbit line or label does not focus it and shows no "Focus: Duna" message.
- [ ] Duna **S**: clicking it focuses it and the stock info panel opens.
- [ ] Leave and enter the Tracking Station: hidden bodies do not flash visible while the scene loads.

### Body context menu in flight
New Sandbox game (patched conics unlocked), launch, then Alt+F12 → Cheats → Set Orbit; map view.
- [ ] Duna **R**: clicking Duna opens no menu.
- [ ] Duna **S**: the menu has only "Focus View", sized for one button, next to Duna, with no flicker.
- [ ] Duna **C**: "Set as Target" and "Focus View". Target it, then Duna **S**: the target is cleared.

### Observatory window
- [ ] Over a Space Center building and over a body in the Tracking Station: clicks inside the window do not reach
      what is under it; after closing it, buildings open normally. (Stock uGUI under the window still receives
      clicks: a known limit.)
- [ ] The **Close** button closes it; it can be dragged.
- [ ] At your usual UI scale and one other: text is sharp and clicks land on the row under the mouse.
- [x] Layout on first open: centred, sections side by side, long content scrolls.
- [ ] Planet pack: the order of bodies and their roles look right.

### Texts and looks
- [ ] Profile, legend, closest-approach phrasing ("best: …") and the reasons a button is disabled read well.
- [ ] Observe and Study reports read well.
- [x] Survey reports read well, with the screen message and message-app entry on completion.
- [x] Study report: the line "Mission Control can now plan missions to <body>."
- [x] R&D science archive: "Observing campaign of <body>", its bar, result text and experiment filter entry.

### Mission Control
`bash tools/autotest.sh contracts-manual` leaves the save `autotest-manual-contracts`: the home moon studied and
offers about it.
- [ ] New Career game: the offers read naturally.
- [x] Select an offer about Minmus, then set Minmus **U** in the DevWindow: the list and text panel clear, other
      offers can still be selected.
- [x] The Archives tab then has nothing about Minmus.

### Optional
- [ ] Contract Configurator with one pack: offers about hidden bodies are removed; `filterContracts = false`
      (ModuleManager patch) keeps them.
- [ ] Development setup, not a release check: attach Rider at the main menu (Run → Attach to Unity Process), load a
      save, a breakpoint in `SkywatchScenario.OnLoad` is hit.

## 3. Not covered yet
Mechanical, but no scenario does it. Candidates for the driver; where noted, only the rule is tested in Core.
- An asteroid or comet in a hidden body's sphere of influence reveals nothing.
- Tracking Station time warp: a vessel crossing into a hidden sphere of influence reveals the body without leaving
  the scene (not confirmed that the game raises the event there).
- A survey that finds more than the confirmation capacity at level 3 (Core).
- A report saved without a duration drops ", N days apart".
- A save that has a body Characterized which new games hide keeps it so on load (Core).
- Completing an accepted contract about a body that is hidden again.
- `filterContracts = false` in game (Core); the Study report without the contracts line in Science mode (Core).
- A planet pack that renames bodies (name scan, Core) or hides some on its own: the installed pack does neither.

## Self-tests (Debug builds)
Read-only checks that log `[Skywatch] [SELFTEST] PASS <id>` / `FAIL <id>: <detail>`; `bash tools/lastlog.sh`
summarises them. They run once per scene load in Tracking Station and Flight, after Skywatch applies visibility, and
on demand with DevWindow → **Run self-tests**.

| check-id | Runs in | Passes when |
|---|---|---|
| `ledger-covers-all-bodies` | any scene with a save loaded | every body in `FlightGlobals.Bodies` has a ledger entry |
| `unknown-bodies-hidden` | Tracking Station, Flight | Unknown bodies: no body, orbit line or name; not focusable or targetable |
| `resolved-orbit-only` | Tracking Station, Flight | Resolved bodies: orbit line + name only; not focusable or targetable |
| `surveyed-not-targetable` | Tracking Station, Flight | Surveyed bodies: body + orbit + name, focusable; not targetable |
| `characterized-full` | Tracking Station, Flight | Characterized bodies: nothing hidden by Skywatch; focusable and targetable |
| `moons-capped-by-parent` | Tracking Station, Flight | no body is presented above its parent |
| `observatory-catalog-matches` | Tracking Station (auto), Space Center (button) | the Observatory rows are exactly the bodies with visible state ≥ Resolved, at that state, each after its parent |
| `observatory-button-registered` | Tracking Station (auto), Space Center (button) | exactly one Skywatch toolbar button in this scene |
| `observatory-activity-valid` | Tracking Station and Flight (auto), Space Center (button) | at most one activity per instrument; end not before start; every instrument exists; none past its end |
| `observation-log-no-unknown` | Tracking Station (auto), Space Center (button) | every body named in the observation log (and what it orbits) is visible as Resolved or above |
| `report-variants-complete` | Tracking Station (auto), Space Center (button) | every report sentence set and closing set is complete |
| `campaign-subjects-visible` | Space Center, Tracking Station, when a campaign exists | every observing campaign belongs to a visible body |
| `offers-reference-known-bodies` | Space Center (button), Tracking Station, Flight | Career: no contract offer references a hidden body |

The four state checks log nothing when no body has that state. Orbit line and name are only observed while a map is
shown, targeting only in Flight. Expected failures: lowering an already paid or reported body with the DevWindow
makes `observation-log-no-unknown` and `campaign-subjects-visible` fail.

## Setup and notes
- **Planet pack:** `KSP-Dev-Planets\GameData\Skywatch` is a junction to the repo's `GameData\Skywatch`, and
  `WinPixEventRuntime.dll` sits next to `KSP_x64.exe` (without it the Development Build fails before writing a log).
  Its `KSP.log` is hard-linked to KSP-Dev's.
- **Known stock noise:** `Screen position out of view frustum` during scene changes; the KSPCommunityFixes
  "Terminating stock loader coroutine" exception at startup; `ApplicationLauncherButton.GetAnchorUR` null references
  when a scenario switches saves without going through the main menu.
- **DevWindow helpers:** set any body's state, **Reset to defaults**, **Run self-tests**, **Apply visibility now**,
  **Log presentation**, **Log catalog**, **Log survey odds**, **Log observe/study**, **Log contracts**,
  **Generate contracts**, **Finish activity now**, Observatory level.
