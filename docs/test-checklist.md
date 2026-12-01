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
| `bash tools/autotest.sh checklist` | defaults and Reset to defaults, saved states (scene change, main menu, saves without Skywatch data, old dev saves), each visible state in the Tracking Station, Space Center and Flight, focus rules, moon caps, vessel rule, Observatory button and catalog, UI scale position, window hidden by building screens, contracts after some days, info panel on focus, no flash while a scene loads, the map context menu per state, target cleared when hidden again. Debug only; works on copies of `skywatch-career-early` and `skywatch-sandbox` |
| `bash tools/autotest.sh archive` | R&D science archive: new game, old results about hidden bodies (kept, unseen), a moon appearing with its campaign, neutral icon then the game's, moon cap, lowering and raising, quickload and reload, both patches failing (Debug), Science mode; Sandbox has no archive |
| `bash tools/autotest.sh archive-clicks` | Real clicks in the science archive (takes over the mouse): every body row, sort button and filter entry, no hidden name after any of them, rows evenly spaced, a state changed with the R&D open showing at the next opening |
| `bash tools/autotest.sh building` | KSC building: placement on the ground, no overlap with stock buildings at any level, click, buying from the stock menu and the window, reasons, Science and Sandbox, save and reload, forced failure, `toolbarButton = always`, flight, older saves |
| `bash tools/autotest.sh rbconflict` | with a stub assembly named ResearchBodies (installed only for the run): the message, no patch, nothing of Skywatch runs, saved data unchanged |
| `bash tools/autotest.sh survey` | cost, alarm, cancel, failed roll, discovery, quickload and reload, completion in other scenes, Science, Sandbox |
| `bash tools/autotest.sh observe` | Observe and Study: cost, duration, reports, observing campaign, gating, too faint, closest approach, stopped activities |
| `bash tools/autotest.sh sky` | sky sectors: level 1 reasons and the home planet's faint companions, finding a planet by its sector, charges, report, history, empty sector, faint companions and the Observe line, a moon found on the second survey, eyepiece, planet and moon never together, quickload, completion in other scenes, level 3, Science, Sandbox, a save without history |
| `bash tools/autotest.sh balance` | not a release check; run when numbers change. Measures the stock system against the balancing targets (CSVs in `.autotest/balance/`). `balance-planets` writes the same report for the planet pack, without targets; both check that every body comes within reach of some level |
| `bash tools/autotest.sh flight` | completion in flight, message app, targeting before and after the Study |
| `bash tools/autotest.sh layout` | window states at UI scales 80–140% (sky band at levels 1 and 3, details with the eyepiece, running activity, both tabs), in the Space Center and the Tracking Station; `result.txt` lists texts that wrap: report paragraphs, profile and reason sentences in the details, the lines beside the eyepiece and the level 1 summary line are expected |
| `bash tools/autotest.sh contracts` | contract filter: refusals, removals without trace, accepted contracts, saved offers, Study report line |
| `bash tools/autotest.sh clicks` | real mouse clicks: Observatory rows at two UI scales, drag, Close, click-through over a building and a body, Tracking Station and flight map clicks per state, the context menu not jumping. Debug only; **takes over the mouse**: leave it alone, the game window must stay in front |
| `bash tools/autotest.sh window-manual` | not a check: prepares the save `autotest-manual-window` (Career, level 2, bodies in every state) and leaves the game open for the manual part |
| `bash tools/autotest.sh gaps` | survey over capacity, older saves and reports, no contracts line in Science mode, other mods' contract types, completing an accepted contract about a hidden body, asteroids and vessels at hidden bodies, a vessel warping into a hidden sphere of influence in the Tracking Station |
| `bash tools/autotest.sh nofilter` | `filterContracts = false` (temporary patch) |
| `bash tools/autotest.sh renamed` | planet pack install with a temporary patch: bodies renamed by `displayName` and by `cbNameLater` (also in the science archive), a body drawn as invisible |
| `bash tools/autotest.sh cc` | Contract Configurator's own offers (install `<KSP_ROOT>-CC`, see below) |
| `bash tools/autotest.sh planets` | discovery and contract filter with a planet pack (setup below), a pack planet found by sector, a moon after Observe, the strip's colours, catalog order and roles, the science archive |

Before a release, also run `archive`, `building`, `survey`, `observe` and `contracts` with `--release`.

After a run, or after playing: `bash tools/lastlog.sh` shows `Skywatch 0.0.1.0 loaded`, fifteen `Patched` lines,
no `Patch not installed` and no Skywatch errors.

## 2. Manual

Only judgement. The save `autotest-manual-window` (`bash tools/autotest.sh window-manual`) is for the window and
building items; `autotest-manual-contracts` (`bash tools/autotest.sh contracts-manual`) helps with the Mission
Control and report items.
- [x] Text is sharp at your usual UI scale and one other.
- [x] Profile, legend, closest-approach phrasing ("best: …") and the reasons a button is disabled read well.
- [x] Observe and Study reports read well.
- [x] Window layout on first open.
- [x] Survey reports, with the screen message and message-app entry on completion.
- [x] Study report: the line "Mission Control can now plan missions to <body>."
- [x] R&D science archive: "Observing campaign of <body>", its bar, result text and experiment filter entry.
- [x] Mission Control with an offer removed while selected; nothing in the Archives tab.

### KSC building
By hand, in a Career game (DevWindow Ctrl+Alt+W for the level):
- [x] Hover the building: highlight and name. Left click: the window. Right click: the menu; texts, price, the preview over
  **Upgrade**, and the reason when funds are short read well.
- [x] The confirmation dialog reads well; Upgrade and Cancel with the mouse.
- [x] The placeholder at levels 1, 2 and 3 from the usual Space Center camera, and from the launch pad in Flight.
- [x] The spot is good (otherwise move it with the DevWindow building buttons and **Log building offset**).
- [x] The building list on the left: the Observatory's icon at the end; left click opens the window.
- [x] The ResearchBodies message in the main menu (`.autotest/rbconflict/01-main-menu.png`) reads well.

### Observatory window
By hand, in a Career game at level 3 with a few bodies known (DevWindow for level and states), then at level 1:
- [x] Sky band: reads as one night sky; the background stars are clearly decoration (fainter and smaller than any body);
  ecliptic, sector dividers, numbers and longitudes are legible; nothing flickers or blurs while dragging the window.
- [x] Warp in the Space Center: the marks, the star and the opposition line move smoothly with time.
- [x] Level 1: the band is clearly disabled (greyed) with its notice readable over it.
- [x] **Survey the surroundings** only in the home planet's details (not on its moons, not on the summary line).
- [x] Home planet's box: moons around it on rings, names next to them; they move with warp. A planet with several known
  moons (Jool): every name readable and clearly of its dot.
- [x] Opposition line: 180° from the star (half the band away), thin and labelled "opposition", visible also when it
  falls next to a sector divider; after warping some days, the star and the line move together.
- [x] Click sectors: border and fill follow, the summary line and its Survey button follow; the
  sector holding the star has its warm tint.
- [x] Hover bodies, moons and the summary line: tooltips (moons, full history sentence) stay inside the window.
- [x] No Unknown body anywhere on the band: no dot, name, moon mark or tooltip (compare with a new game).
- [x] State colours: Resolved amber, Surveyed blue, Characterized green, each with its word; readable on the selected row.
- [x] Only the catalog (when long) and the log / How it works area scroll; no scroll inside a scroll, no horizontal bar.
- [x] Details: the eyepiece beside the lines reads well; **Observe** / **Study** work; **Survey its sector** and
  **Survey surroundings** show only under a "Faint companions" line, and work.
- [x] Details at 140% UI scale, a planet with "Faint companions": the scrollbar appears, the wheel works over the column,
  and the action button at the end can be clicked.
- [x] A planet with a moon just beyond reach (Eve Surveyed, Gilly Unknown, level 2) shows the "Faint traces near it" sentence,
  without a button; otherwise "No companions seen."
- [x] Spacing: the sections are clearly apart, tabs read as tabs.
- [x] Texts: header line, "faint companions" in the catalog, the short prices on buttons (full sentence on hover),
  history lines, the six How it works lines and the legend.
- [x] The slightly transparent window is readable over the Space Center (buildings, snow) and the Tracking Station, and
  text is sharp at your usual UI scale.

### Science archive
Clicks, spacing, a change made with the R&D open and the pack's nesting are covered by `archive-clicks` and `planets`.
With the pack, some gas giants have a white or black picture; the game's unfiltered archive shows the same.

By eye (screenshots `02-archive-clicks-minmus` of `archive-clicks`, or the R&D building):
- [x] The grey disc of a body whose orbit is only determined, next to the game's pictures: does it read well?

## 3. Not covered
- Kerbal Konstructs and Kerbal Construction Time with the Observatory building.
- A custom `model` path and a fourth `LEVEL` node in game (parsing is unit tested).
- Contract packs and planet packs other than the ones used here (Anomaly Surveyor, Tourism Plus, OPM).
- Screen shapes where the `clicks` scenario cannot find its targets: it says so and fails rather than pass.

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
| `observatory-button-registered` | Tracking Station (auto), Space Center (button) | Tracking Station: exactly one Skywatch toolbar button; Space Center: one or none, as `observatory-entry-point` |
| `observatory-entry-point` | Space Center (button) | the building works and there is no button, or it does not and there is one (`always`: both) |
| `observatory-building-level` | Space Center (button), Flight near the KSC | the model is the one of Skywatch's level (Sandbox: the highest) |
| `observatory-activity-valid` | Tracking Station and Flight (auto), Space Center (button) | at most one activity per instrument; end not before start; every instrument exists; none past its end; a sector survey names a sector 1–8 and its instrument surveys sectors |
| `observation-log-no-unknown` | Tracking Station (auto), Space Center (button) | every body named in the observation log (and what it orbits) and in the region history is visible as Resolved or above |
| `observatory-fonts-loaded` | the first time the window builds its skin | the four fonts of the bundle loaded |
| `sky-strip-no-unknown` | Space Center (button), Tracking Station, once the window has built the strip | every name drawn on the band and in the eyepiece, and the models behind them (moon marks, the home planet's view), hold only known bodies; nothing of the home system on the band or eyepiece; companions only on Surveyed or above |
| `top-reach-covers-system` | Space Center, when the top level's reach is automatic | the top level reaches the loaded system's faintest body at its closest |
| `report-variants-complete` | Tracking Station (auto), Space Center (button) | every report sentence set and closing set is complete |
| `campaign-subjects-visible` | Space Center, Tracking Station, when a campaign exists | every observing campaign belongs to a visible body |
| `archive-lists-visible-bodies` | Space Center, each time the R&D archive is built, and the button while it is open | Career and Science: every body row is visible Resolved or above, every such body has a row (not checked with Kopernicus, which can hide bodies itself) and every result belongs to a listed body or to none |
| `offers-reference-known-bodies` | Space Center (button), Tracking Station, Flight | Career: no contract offer references a hidden body |

The four state checks log nothing when no body has that state. Orbit line and name are only observed while a map is
shown, targeting only in Flight. Expected failures: lowering an already paid or reported body with the DevWindow
makes `observation-log-no-unknown` and `campaign-subjects-visible` fail.

## Setup and notes
- **Contract Configurator:** keep it out of the dev installs: it replaces Mission Control, and a pack can disable
  stock contract types (Tourism Plus disables stock tourism), so the other scenarios would no longer test stock.
  For `cc`, make a throwaway copy (about 7 GB) and delete it afterwards. Copy KSP-Dev to `<KSP_ROOT>-CC` without
  following junctions (`robocopy <KSP_ROOT> <KSP_ROOT>-CC /E /XJ`), link its `GameData\Skywatch` to the repo's
  (`mklink /J`), then `ckan.exe install ContractConfigurator-AnomalySurveyor ContractConfigurator-Tourism`.
  Before deleting the copy, remove that junction with `rmdir`, so the repo's folder is not touched.
- **Planet pack:** `KSP-Dev-Planets\GameData\Skywatch` is a junction to the repo's `GameData\Skywatch`, and
  `WinPixEventRuntime.dll` sits next to `KSP_x64.exe` (without it the Development Build fails before writing a log).
  Its `KSP.log` is hard-linked to KSP-Dev's.
- **Known stock noise:** `Screen position out of view frustum` during scene changes; the KSPCommunityFixes
  "Terminating stock loader coroutine" exception at startup; `ApplicationLauncherButton.GetAnchorUR` null references
  when a scenario switches saves without going through the main menu.
- **DevWindow helpers:** set any body's state, **Reset to defaults**, **Run self-tests**, **Apply visibility now**,
  **Log presentation**, **Log catalog**, **Log survey odds**, **Log observe/study**, **Log contracts**,
  **Generate contracts**, **Finish activity now**, **Log sky** (names hidden bodies), **Clear history**, Observatory
  level, building placement (**Log building offset**), **Force building failure**, **Log archive** (names hidden bodies), **Fail archive patch**.
