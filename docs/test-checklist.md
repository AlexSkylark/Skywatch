# In-game test checklist

Manual tests for what unit tests cannot cover. New steps are added here as features land;
Alex runs them in `D:\KSP\KSP-Dev` (or `KSP-Dev-Planets` for planet packs) before each release.

## v0.01 — First Light

### Smoke test: the pipeline works
- [ ] `dotnet build Skywatch.sln` succeeds; `GameData/Skywatch/Plugins/` has `Skywatch.dll` and `Skywatch.pdb`.
- [ ] Start KSP-Dev. `bash tools/lastlog.sh` shows `[Skywatch] Skywatch 0.0.1.0 loaded`, no Skywatch errors.
- [ ] Same log: eleven `[Skywatch] Patched <Type>.<Method>(<params>)` lines (`OrbitRenderer.DrawOrbit(DrawMode)`,
      `OrbitRenderer.CanDrawAnyIcons()`, `PlanetariumCamera.SetTarget(MapObject)`, `PlanetariumCamera.SetTarget(CelestialBody)`,
      `SpaceTracking.onCBIconClicked(CelestialBody)`, `FlightGlobals.SetVesselTarget(ITargetable, Boolean)`,
      `SetAsTarget.CheckAvailable()`, `FocusObject.CheckAvailable()`, `OrbitTargeter.SetMenuMode(MenuDrawMode, OrbitDriver)`,
      `MapContextMenu..ctor(String, IScreenCaster, Callback, MapContextMenuOption[])`,
      `Contract.Generate(Type, ContractPrestige, Int32, State)`) and no `Patch not installed` error.
- Known stock noise, not a Skywatch error: `Screen position out of view frustum` during scene changes (stack in
  `UnityEngine.SendMouseEvents`, `Mouse.CheckHoveredPart` or `PatchedConics._ScreenCast`; confirmed in a session
  without Skywatch: 6 occurrences), and the KSPCommunityFixes "Terminating stock loader coroutine" exception at startup
  (intended by KSPCF). The Development Build adds a stack trace to every Player.log line, errors or not.
- [ ] Debugger: breakpoint in `SkywatchScenario.OnLoad`. At the main menu, attach Rider
      (Run → Attach to Unity Process → WindowsPlayer), then load `skywatch-sandbox`. The breakpoint is hit.
      (`Bootstrap.Awake` runs during the loading screen, too early to attach in time.)

### Self-tests (Debug builds)
Read-only checks that log `[Skywatch] [SELFTEST] PASS <id>` / `FAIL <id>: <detail>`; `bash tools/lastlog.sh`
summarises them under "Self-tests". They run automatically once per scene load in Tracking Station and Flight,
right after Skywatch applies visibility for the scene (Tracking Station: `OnMapEntered` + map nodes created;
Flight: `onFlightReady`; 300-frame fallback if that never happens), and on demand with
DevWindow → **Run self-tests** (any scene with a save loaded).

| check-id | Runs in | Passes when |
|---|---|---|
| `ledger-covers-all-bodies` | any scene with a save loaded | every body in `FlightGlobals.Bodies` has a ledger entry |
| `unknown-bodies-hidden` | Tracking Station, Flight | Unknown bodies: no body, orbit line or name; not focusable or targetable |
| `resolved-orbit-only` | Tracking Station, Flight | Resolved bodies: orbit line + name only; not focusable or targetable |
| `surveyed-not-targetable` | Tracking Station, Flight | Surveyed bodies: body + orbit + name, focusable; not targetable |
| `characterized-full` | Tracking Station, Flight | Characterized bodies: nothing hidden by Skywatch; focusable and targetable |
| `moons-capped-by-parent` | Tracking Station, Flight | no body is presented above its parent |
| `observatory-catalog-matches` | Tracking Station (auto), Space Center (button) | the Observatory rows are exactly the bodies with visible state ≥ Resolved, at that state, each after its parent; nothing from an Unknown body |
| `offers-reference-known-bodies` | Space Center (button), Tracking Station, Flight | Career: no contract offer references a hidden body (see "Contract filter") |
| `observatory-button-registered` | Tracking Station (auto), Space Center (button) | exactly one Skywatch toolbar button in this scene |
| `observatory-activity-valid` | Tracking Station and Flight (auto), Space Center (button) | at most one activity per instrument; end not before start; every instrument exists; none past its end |
| `observation-log-no-unknown` | Tracking Station (auto), Space Center (button) | every body named in the observation log (and what it orbits) is visible as Resolved or above; skipped when the log is empty |
| `report-variants-complete` | Tracking Station (auto), Space Center (button) | every report sentence set and closing set is complete; every orbit sentence names what is orbited |

The four state checks log nothing when no body has that visible state. Orbit line and name are only
observed while the map is shown (Tracking Station, map view in flight), targeting only in Flight. Targetability
has no read-only flag in the game: the checks read Skywatch's guard decision and confirm the `SetVesselTarget`
patch is installed; a FAIL on "target" says so.

- [ ] Debug build, load `skywatch-career-early`, open the Tracking Station. `lastlog.sh` → no FAIL; `ledger-covers-all-bodies`,
      `unknown-bodies-hidden`, `characterized-full` and `moons-capped-by-parent` listed.
      Log has `[DBG] Self-tests: auto-run in TRACKSTATION (after visibility applied, OnMapEntered)`
      (if it says "running anyway" or `fallback`, note it: the scene-ready event did not arrive).
- [ ] Ctrl+Alt+W → **All Unknown** → **Run self-tests**: a new set of lines, no FAIL, and `[DEV] Self-tests: ran N checks in TRACKSTATION`.
- [ ] Launch a vessel (Flight): one more auto-run line, `(after visibility applied, onFlightReady)`.
      Open the map (M) and click **Run self-tests** again: the orbit and name sub-checks now apply too, still no FAIL.
- [ ] Space Center: no auto-run line; the button still works.
- [ ] `bash tools/check-release.sh` → every line `ok`, exit code 0.

### DevWindow: Reset to defaults
DevWindow changes are written to the save like real progress. **Reset to defaults** puts every body back
in its new-game state (same rule as registering bodies on load).
- [ ] Load `skywatch-career-early`, Ctrl+Alt+W → **All Unknown** → **Reset to defaults**. Log: `[DEV] Reset to defaults: N bodies changed.`
      with one `[DBG] Reset <body>: Unknown -> Characterized.` per body that changed. Window: Sun, home world and its most
      prominent moon (largest apparent diameter from the home world; stock: Mun) = Characterized, rest = Unknown (stock: Minmus = Unknown).
- [ ] Saves created before the prominent-moon rule (e.g. `skywatch-career-early`) keep Minmus Characterized on load (saved
      state is never lowered); **Reset to defaults** logs `[DBG] Reset Minmus: Characterized -> Unknown.` and hides it.
- [ ] Click it again: `0 bodies changed`.
- [ ] Change scene (e.g. Tracking Station → Space Center; the log shows `Game State Saved`), then reload the save:
      the reset state is kept. Staying in one scene does not save: reloading right after the reset discards it.

### Persistence
- [ ] New career game → Ctrl+Alt+W shows all bodies. Sun, Kerbin, Mun = Characterized; Minmus and all others = Unknown.
      (Science mode: same. Game mode reaches `DiscoveryDefaults` through `SkywatchScenario.Mode`, so Sandbox differs, below.)
- [ ] New sandbox game → every body = Characterized; nothing is hidden in the Tracking Station or map view.
- [ ] Load `skywatch-sandbox` (created before the game mode was wired in, so it still has Career-style entries):
      **Reset to defaults** → every body Characterized, `N bodies changed`. Change scene to save it. Do this once per old dev Sandbox save.
- [ ] Set Duna to Surveyed in the DevWindow → go to the tracking station and back (scene change) → still Surveyed.
- [ ] Save, quit to main menu, reload → still Surveyed. `persistent.sfs` has a `SCENARIO { name = SkywatchScenario ... BODIES { Duna = Surveyed } }` block.
- [ ] Old save without Skywatch data loads without errors; every body gets its default state.

### Planet pack (KSP-Dev-Planets)
Setup (once): `KSP-Dev-Planets\GameData\Skywatch` must be a junction to the repo's `GameData\Skywatch` (same as
KSP-Dev), and `WinPixEventRuntime.dll` must sit next to `KSP_x64.exe` (the Development Build player needs it; without
it the game fails before writing any log). Its `KSP.log` is hard-linked to KSP-Dev's, so `lastlog.sh` reads it as is.
The installed pack (OPM) has no barycenters, `cbNameLater` or invisible bodies; those cases need another pack.
- [ ] New career game: the pack's extra bodies appear in the DevWindow as Unknown; nothing else breaks.
- [ ] Same game: of the home world's moons, only the one with the largest apparent diameter seen from the home world
      (radius ÷ semi-major axis) is Characterized; every other home moon is Unknown.
- [ ] Same game, Tracking Station: the home world is visible, even if the pack makes it a moon. The pack's Unknown bodies are hidden,
      and anything the pack hides on its own (barycenters, invisible bodies) stays hidden after **All Characterized**.
      Self-tests: no FAIL.

### Hiding bodies
Spec: `docs/specs/v0.01-hide-bodies.md`. What each visible state shows (the 1.12 Tracking Station has no
body list, only vessels, so there is no list column):

| Visible state | Body | Orbit line | Name | Focus | Target |
|---|---|---|---|---|---|
| Unknown | – | – | – | – | – |
| Resolved | – | yes | yes | – | – |
| Surveyed | yes | yes | yes | yes | – |
| Characterized | yes | yes | yes | yes | yes |

DevWindow helpers: **Apply visibility now** re-applies at once (`[DEV] Visibility applied (N applies in this scene).`);
**Log presentation** writes one `[DEV] <body>: own=… visible=… | expected … | observed …` line per body
(`y` shown, `n` hidden, `-` not observable here). Use it to describe anything that looks wrong.

Use a body with no vessels at it (stock: Duna) unless the step says otherwise. Run `bash tools/lastlog.sh` after each block.
- [ ] New Career game (or `skywatch-career-early` after **Reset to defaults**), open the Tracking Station. Only Sun, Kerbin
      and Mun (plus bodies hosting vessels) are drawn; Minmus is hidden.
      No orbit line, name or body for the rest. Tab cycling skips them.
- [ ] DevWindow: Duna → **R**. Without changing scene: Duna's orbit line and name appear, no body. Clicking the orbit or
      label does not focus it, no "Focus: Duna" message appears, and the log has
      `[DBG] Tracking Station click on Duna ignored: not focusable.` and no `NullReferenceException`
      (regression: the icon click used to throw in `PlanetariumCamera.SetTarget`).
- [ ] Surveyed and Characterized look the same in the Tracking Station (v0.01: the only difference is targeting, in
      flight; surface info comes with the observation profile in v0.1).
- [ ] Duna → **S**: the body appears, it can be focused (click, Tab), and the stock info panel opens.
- [ ] Duna → **C**: fully visible.
- [ ] Duna → **U** while the camera is focused on Duna: everything disappears and the camera moves to the home world.
- [ ] Space Center → Tracking Station (scene change): the states set above are still applied after the scene loads.
      Hidden bodies do not flash visible first (if they do, note how long).
- [ ] Space Center sky: a hidden body's mesh is not drawn there either (the scaled body is shared by every scene).
- [ ] Launch a vessel. Flight camera: Unknown/Resolved bodies are not drawn in the sky. Map view (M, several times):
      same rules as the Tracking Station.
- [ ] Body context menu in flight (left-click on the icon). **Stock only opens it when patched conics are unlocked:**
      in Career that needs Tracking Station level 2 (`skywatch-career-early` has level 1, so no menu at all, with or
      without Skywatch). Use `skywatch-sandbox` (DevWindow works there too) or a Career save with the upgrade, and a
      vessel in orbit (Alt+F12 → Cheats → Set Orbit). Then:
      - Duna → **R**: clicking Duna opens no menu (log: `[DBG] Context menu for Duna not opened: no option available.`).
      - Duna → **S**: the menu has only "Focus View" and is sized for one button (no empty slot). Log:
        `[DBG] Context menu '…Duna…': 1 blocked option(s) removed.` and `[DBG] Context menu shrunk: minHeight 100 -> content (N px).`
        The menu opens anchored next to Duna, with no one-frame flicker elsewhere.
      - Duna → **C**: the normal menu with "Set as Target" and "Focus View".
      - With Duna targeted, Duna → **S**: the target is cleared and the log has
        `Target cleared: Duna is not characterized (visibility applied).`
- [ ] Quit to the main menu and load `skywatch-sandbox` (after its Reset to defaults): every body is visible, so nothing
      hidden in the previous save carried over.
- [ ] `lastlog.sh` after each scene: no Skywatch exceptions.

### Visibility rules
Moons are capped by their parent, revealing goes up the hierarchy, and a body with a vessel is never hidden.
- [ ] Tracking Station, Duna → **R**, Ike → **C**: Ike shows as Resolved (orbit + name only). `moons-capped-by-parent` PASS.
- [ ] Duna → **S**: Ike shows as Surveyed. Duna → **C**: Ike shows as Characterized (it kept its own state).
- [ ] Vessel at a hidden body, load time: in a save with a vessel at Duna or Ike (`skywatch-career-late`, or make one with
      the cheat menu, Alt+F12 → Set Orbit), set Duna and Ike → **U**, change scene to save, reload. On load the log shows
      `Revealed ... (vessel present)` for the vessel's body and Duna, and both are fully visible.
- [ ] Vessel at a hidden body, SOI entry: in flight, Duna and Ike → **U**, then Alt+F12 → Set Orbit around Ike.
      Ike and Duna are revealed as Characterized, Duna first in the log.
- [ ] DevWindow → **U** on the body the active vessel orbits: it comes straight back as Characterized, logged with `vessel present`.
- [ ] Asteroids/comets: a tracked asteroid in a hidden body's SOI (if available) reveals nothing.
- [ ] Tracking Station, time warp with a vessel crossing into a hidden body's SOI (if you have one on such a trajectory):
      the body is revealed without leaving the scene. If it is only revealed on the next scene change, note it
      (`onVesselSOIChanged` in the Tracking Station was not confirmed by research).
- [ ] Old save without Skywatch data (Career): opens with defaults, and bodies with vessels are revealed and logged. No errors.

### Observatory window
Spec: `docs/specs/v0.01-observatory-ui.md`. Read-only catalog of known bodies; DevWindow **Log catalog** writes
one `[DEV] Catalog: <body> depth=<n> visible=<state> role=<role>` line per row. Run `bash tools/lastlog.sh`
after each block.
- [ ] Release and Debug builds: load `skywatch-career-early`. Space Center: one Skywatch button in the stock
      toolbar (placeholder icon: a white ring with a dot); clicking it opens and closes the Observatory window, and so
      does the window's **Close** button. Log (Debug): `[DBG] Observatory button added in SPACECENTER.` Tracking
      Station: same. Launch a vessel and open the Editor: no button.
- [ ] Space Center ↔ Tracking Station three times: always exactly one button; each scene logs one `Observatory button
      added` and one `Observatory button removed.` In the Space Center, DevWindow → **Run self-tests** →
      `observatory-button-registered` PASS. Log: no Skywatch exceptions.
- [ ] Space Center, window open, click a building (e.g. R&D) outside the window: the window hides while the building
      screen is open and comes back when you leave it.
- [ ] Space Center, window open over a building: clicking inside the window does not open the building. Close the
      window: buildings open normally (no stuck input lock). Tracking Station: clicking the window does not focus
      or select the body under it.
- [ ] `skywatch-career-early` after **Reset to defaults** (or a new Career game): Sun at the top (Star), Kerbin under
      it (Planet, "home" tag), Mun under Kerbin (Moon), all Characterized. Minmus is absent, and nothing on Kerbin's
      row or in its details hints at a second moon (no count, no placeholder, no gap).
- [ ] With the window open, DevWindow: Duna → **R**. Without reopening, Duna appears under the Sun after Kerbin, as
      Resolved. Select it: details show name, state, Planet and "orbits Sun", and no surface data.
- [ ] Ike → **C** while Duna is **R**: Ike is listed under Duna as Resolved, role Moon. Duna → **C**: Ike becomes Characterized.
- [ ] Select Duna, then Duna → **U**: Duna and Ike disappear and the details box is cleared.
- [ ] **All Unknown** with no vessels at any body (or note which bodies come back with `vessel present`): the window
      shows only revealed bodies, or the "no bodies known yet" line. **Reset to defaults** restores the list.
- [ ] Tracking Station: **Run self-tests** (and the auto-run on entry) → `observatory-catalog-matches` and
      `observatory-button-registered` PASS. Repeat after each DevWindow change above. Space Center: same via the button.
- [ ] **Log catalog** in the steps above: one line per row, in the order shown, then `[DEV] Catalog: N entries.`
- [ ] Names never wrap: the root's row, its details title and "Orbits The Sun" on a planet's details each stay on one
      line (regression: the skin's wrapping split "The Sun" over two lines). Only the "discovery is off" note wraps.
- [ ] New Sandbox game (or `skywatch-sandbox` after its Reset to defaults): every body listed as Characterized,
      with the note that discovery is off in this game mode.
- [ ] Planet pack (`KSP-Dev-Planets`), new Career game: the pack's bodies follow the same rules, ordered by orbit
      under their parent, with the right roles; the home world is listed (with its parent above it if the pack makes
      it a moon). Self-tests: no FAIL.
- [ ] Game options: change the UI scale; the window grows or shrinks with it, its top-left corner stays where it was
      (regression: it used to jump, because `GUI.matrix` also scales the position), it stays on screen, text stays
      sharp, and clicks land on the row under the mouse (the window is scaled with `GUI.matrix`; if text blurs or clicks miss, note it: the
      fallback is scaling fonts and the rect instead).
- [ ] Clicks that land on stock uGUI *under* the window (Tracking Station vessel list, KSC Quit button) still reach
      it: a known IMGUI limit. The window opens centred; drag it aside if it covers something you need.
- [ ] `bash tools/check-release.sh` → every line `ok`.

## v0.1 — Galileo

### Survey of the surroundings (slice 1)
Spec: `docs/specs/v0.1-survey-surroundings.md`. DevWindow helpers (Debug): **Observatory level 1/2/3**, **Finish
activity now** (the activity completes on the next frame) and **Log survey odds** (one `[DEV] Odds: <body> mag=…
margin=… chance=… candidate=… inSpaceHigh=… recovery=…` line per Unknown body of the surroundings; it names hidden
bodies, so it exists only in Debug). Settings: `docs/settings.md`.

**Automated** (no manual run needed): `bash tools/autotest.sh survey` covers Career cost, alarm, cancel, failed roll,
discovery by warping, quickload and reload, completion in the Tracking Station and Editor, window sections at UI scale
100% and 140%, Science, Sandbox and a save without Observatory data; `survey --release` repeats it on the Release
build; `planets` covers the planet pack. Results and screenshots: `.autotest/<scenario>/`.
**Still manual:** real clicks (click-through, dragging), completion in Flight, the orbit line seen on the map, and the
judgement of looks and wording.

- [x] Window layout: on first open it is centred on screen and wider; survey button with cost beside it; **Observation
      log** and **How it works** side by side; **Close** centred and always visible. Both sections open: what does not
      fit scrolls and the window stays on screen, also at a larger UI scale.
- [x] Report header: "KSC Observatory, <date>. Two exposures of the surroundings of Kerbin, N days apart, compared for
      anything moving against the background stars." (N = the survey's duration, also after **Finish activity now**;
      "1 day apart" when it is one). A report saved without a duration drops ", N days apart".
- [x] Startup log: no `[Skywatch] Settings:` warnings with the shipped `Settings.cfg`.
- [x] **New Career game**, Space Center, Observatory window: panel shows "Observatory level 1", "Reaches magnitude 1 ·
      Speed 1×", "Confirms up to 1 object per survey", and the button **Survey the surroundings of Kerbin** with
      "1,000 funds" and a 4-day duration. The catalog row of Mun shows "magnitude … now" (Sun and Kerbin show none).
      **Log survey odds**: Minmus `chance=0.950 candidate=True`; note its `inSpaceHigh` value.
- [x] Click the survey: funds drop by 1,000; the log has `Survey 1 started: surroundings of Kerbin…`; the stock Alarm
      Clock app lists "Skywatch: survey ends". The panel shows the running survey with progress, time left and **Cancel**.
- [x] Warp in the Space Center: warp stops by itself at the end (alarm, no stock alarm dialog). A screen message (10 s)
      "Survey of the surroundings of Kerbin: orbit determined for Minmus." and a blue message-app entry "Survey
      complete" (same text + "Full report in the Observatory.") appear. Minmus (stock) is Resolved: in the catalog with
      its magnitude, on the Tracking Station map as orbit line + name. The Observation log shows the report: header;
      "Minmus, very bright: <how it was seen> <how the orbit was fixed>" (stock Minmus is about −7, below −5, so the
      very bright set applies; the orbit sentence comes from the moon set and names Kerbin); a first-discovery closing; "+N
      science, +N reputation." Science and reputation went up accordingly. Log: `orbit determined for Minmus`,
      `Survey 1 complete`.
- [x] Report variants: no line names a size, atmosphere, surface or appearance; at most one body line per report has a
      humorous part, and never both parts; two bodies in one report do not share a sentence.
- [x] Report text is stable: close and reopen the window, change scene, quicksave and quickload: the same sentences.
      Reports saved before this change still show, with the header without a day count.
- [x] If the 95% roll failed: the report reads "Nothing new brighter than magnitude 1 in the surroundings of Kerbin:
      only known objects and background stars.", then "Faint traces near the limit of the instrument, too weak to tell
      from noise. Another try, or a better instrument, may settle it.", then a nothing-new closing; no rewards line. The
      short form is "Survey of the surroundings of Kerbin: nothing new. Faint traces near the limit." A new survey can
      be started for 1,000 funds again.
- [x] A second survey right after: nothing new (no candidate left in the surroundings at level 1). No planet is ever
      confirmed at level 1.
- [x] **Cancel** a running survey: "Survey cancelled." on screen, no refund, no report, the alarm is gone.
- [x] **Quicksave before the end**, let it complete, quickload, let it complete again (or **Finish activity now**):
      same result both times; funds charged only once.
- [x] Start a survey, save, change scene (Tracking Station, Flight, Editor) and complete it there (**Finish activity
      now** in the Editor, where game time does not run): it completes once, in the first scene that notices it.
- [ ] Capacity and hint: set the level to **3** (capacity 3) in the DevWindow and make several moons of the home
      planet candidates (planet pack, or set the home moons to **U**); a survey confirms the brightest, and the report
      says "N more moving objects show up on the exposures, but there was no time to follow them up." ("1 more moving
      object shows up … follow it up." for one) when more were found than the capacity; the short form adds "More moving
      objects await follow-up."
      Partly verified (before the new report text): level 3 confirmed both home moons, and the hint appeared at level 1.
      Overflow at level 3 needs four or more candidates, which neither dev install has.
- [x] **Science mode** new game: no cost on the button, the report shows only science. **Sandbox**: no survey controls,
      only the "discovery is off" note.
- [x] **v0.01 save** (e.g. `skywatch-career-early`): loads with level 1, no activity, bodies keep their states.
- [x] Self-tests after each step: `observatory-activity-valid`, `observation-log-no-unknown` and
      `report-variants-complete` PASS.
      Expected failure: setting an already reported body back to **U** in the DevWindow makes
      `observation-log-no-unknown` fail until a survey confirms that body again.
- [x] Planet pack (`KSP-Dev-Planets`), new Career game: the surroundings follow the home planet; **Log survey odds**
      lists only bodies of the home system, with magnitudes from the pack's own scale.
- [x] Release build: the survey works the same; no `[DEV]` lines; `bash tools/check-release.sh` → every line `ok`.

### Observe and study (slice 2)
Spec: `docs/specs/v0.1-observe-study.md`. DevWindow helpers (Debug): **Finish activity now** (every kind) and
**Log observe/study** (one `[DEV] Plan: <body> state=… mag=… margin=… observeDays=… studyDays=… best=… bestInDays=…`
line per body visible Resolved or Surveyed).

**Automated:** `bash tools/autotest.sh observe [--release]` covers cost, duration, alarm, cancel, busy, the Minmus loop
with reports and the observing campaign (10% / 40% / 100%), quickload, study and survey again (no science), moon gating, too faint, the closest-approach error for Duna,
Dres and Jool, stopped activities, completion in the Tracking Station and Editor, Science, Sandbox and a running survey
save. `planets` adds observe and study of the home moon and a pack planet's closest approach.
It also covers a quickload during an observation, cancelling a study, a moon blocked while its planet is only
Surveyed and the study of a body saved as Surveyed. A game saved by slice 1 was checked once in game (the running
survey completed, the log was kept, the home moon could then be observed); its saved data is a Core test.
`bash tools/autotest.sh flight` launches a craft and covers completion in flight (warp stopped, no dialog, one report and
message-app entry) and targeting the home moon: refused until the study completes, then set and shown in the map view.
Results and screenshots: `.autotest/<scenario>/`.
`bash tools/autotest.sh layout` walks the window through its states at UI scales 80–140% and lists in `result.txt` every
text that does not fit on one line (only report paragraphs are expected there).

**Self-tests:** `observatory-activity-valid`, `observation-log-no-unknown`, `report-variants-complete` (extended) and
`campaign-subjects-visible` (new; Space Center and Tracking Station, only when a campaign exists). Expected
failures: lowering an already paid or reported body with the DevWindow.

**Manual:**
- [ ] Observatory window, new Career game after finding Minmus: click the Minmus row → magnitude, closest approach and
      **Observe Minmus** "1,000 funds, 6 days"; click it. The panel shows "Observing Minmus: …" with **Cancel**, and the
      survey button reads "The Observatory is busy."
- [ ] After it completes: click Minmus → profile and **Legend** (click it, scroll with it open); **Study Minmus**.
      Window width and the "best: …" part of the rows read well, also at your usual UI scale.
- [x] R&D building → science archive: "Observing campaign of Minmus", the bar at 10% after the survey, 40% after
      Observe and full after Study, with the science reported; click the row (result text). Check the title again after
      a quickload, and the "Observing campaign" entry of the experiment filter.
- [ ] Message app: "Observation complete" and "Study complete".
- [ ] Judge the wording: profile, report texts, closest-approach phrasing, reasons.

### Contract filter
**Automated:** `bash tools/autotest.sh contracts [--release]` covers, in a new Career game: candidates and offers after
several generations (brand-new, first moon reached, hidden moon in progress tracking), refusals, no change to funds,
science, reputation, roster, vessels, waypoints or finished contracts; removal of an existing offer with Mission Control
open, nothing of it in the save; the Study report line and its quickload; accepted contracts kept; saved offers removed
in the Space Center and the Tracking Station; Science mode and Sandbox. `planets` also generates contracts with the pack.

**Self-test:** `offers-reference-known-bodies`: in Career, no offer references a hidden body, by field or text. Skipped
without a contract system or with the filter off. It runs on its own in the Tracking Station and Flight; in the Space
Center use DevWindow -> **Run self-tests**.

**DevWindow:** **Log contracts** (one `[DEV] Contract:` line per contract the game holds), **Generate contracts**.

**Ready-made save:** `bash tools/autotest.sh contracts-manual` leaves `autotest-manual-contracts` in the dev KSP, with
Minmus studied (its report in the Observatory log) and offers about it in Mission Control. Use it for the last two
wording and mouse checks below.

**Manual:**
- [ ] New Career game: open Mission Control. The offers read naturally and none names Minmus. Open it again after a
      few in-game days.
- [x] After a few removals, the Mission Control archive tab has nothing about Minmus.
- [x] Select an offer about Minmus with the mouse (after studying it), then set Minmus to Unknown in the DevWindow:
      the list and the text panel clear without errors, and the other offers can still be selected and accepted.
- [x] Judge the line "Mission Control can now plan missions to Minmus." in its place in the Study report.
- [ ] Optional, with Contract Configurator and one contract pack: offers about hidden bodies are removed;
      `filterContracts = false` (ModuleManager patch) keeps them.
