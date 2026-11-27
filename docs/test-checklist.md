# In-game test checklist

Manual tests for what unit tests cannot cover. New steps are added here as features land;
Alex runs them in `D:\KSP\KSP-Dev` (or `KSP-Dev-Planets` for planet packs) before each release.

## v0.01 — First Light

### Smoke test: the pipeline works
- [ ] `dotnet build Skywatch.sln` succeeds; `GameData/Skywatch/Plugins/` has `Skywatch.dll` and `Skywatch.pdb`.
- [ ] Start KSP-Dev. `bash tools/lastlog.sh` shows `[Skywatch] Skywatch 0.0.1.0 loaded`, no Skywatch errors.
- [ ] Debugger: breakpoint in `SkywatchScenario.OnLoad`. At the main menu, attach Rider
      (Run → Attach to Unity Process → WindowsPlayer), then load `skywatch-sandbox`. The breakpoint is hit.
      (`Bootstrap.Awake` runs during the loading screen, too early to attach in time.)

### Self-tests (Debug builds)
Read-only checks that log `[Skywatch] [SELFTEST] PASS <id>` / `FAIL <id>: <detail>`; `bash tools/lastlog.sh`
summarises them under "Self-tests". They run automatically once per scene load (Tracking Station: after
`OnMapEntered`, or after 300 frames if it never fires; Flight: after `onFlightReady`), and on demand with
DevWindow → **Run self-tests** (any scene with a save loaded).

| check-id | Runs in | Passes when |
|---|---|---|
| `ledger-covers-all-bodies` | any scene with a save loaded | every body in `FlightGlobals.Bodies` has a ledger entry |
| `unknown-bodies-hidden` | Tracking Station, Flight | Unknown bodies: no body, orbit line, name or list entry; not focusable or targetable |
| `resolved-orbit-only` | Tracking Station, Flight | Resolved bodies: orbit line + name only; not listed, focusable or targetable |
| `surveyed-not-targetable` | Tracking Station, Flight | Surveyed bodies: body + orbit + name, listed, focusable; not targetable |
| `characterized-full` | Tracking Station, Flight | Characterized bodies: nothing hidden by Skywatch; targetable |
| `moons-capped-by-parent` | Tracking Station, Flight | no body is presented above its parent |

The four state checks log nothing when no body has that visible state. From the hiding feature on
(`docs/specs/v0.01-hide-bodies.md`), the auto-run happens right after Skywatch applies visibility in the scene.

- [ ] Debug build, load `skywatch-career-early`, open the Tracking Station. `lastlog.sh` → no FAIL; `ledger-covers-all-bodies`,
      `unknown-bodies-hidden`, `characterized-full` and `moons-capped-by-parent` listed.
      Log has `[DBG] Self-tests: auto-run in TRACKSTATION (OnMapEntered)` (if it says "running anyway", note it: `OnMapEntered` did not fire).
- [ ] Ctrl+Alt+W → **All Unknown** → **Run self-tests**: a new set of lines, no FAIL, and `[DEV] Self-tests: ran N checks in TRACKSTATION`.
- [ ] Launch a vessel (Flight): one more auto-run line, `(onFlightReady)`.
- [ ] Space Center: no auto-run line; the button still works.
- [ ] `bash tools/check-release.sh` → every line `ok`, exit code 0.

### DevWindow: Reset to defaults
DevWindow changes are written to the save like real progress. **Reset to defaults** puts every body back
in its new-game state (same rule as registering bodies on load).
- [ ] Load `skywatch-career-early`, Ctrl+Alt+W → **All Unknown** → **Reset to defaults**. Log: `[DEV] Reset to defaults: N bodies changed.`
      with one `[DBG] Reset <body>: Unknown -> Characterized.` per body that changed. Window: Sun, home world and its moons = Characterized, rest = Unknown.
- [ ] Click it again: `0 bodies changed`.
- [ ] Change scene (e.g. Tracking Station → Space Center; the log shows `Game State Saved`), then reload the save:
      the reset state is kept. Staying in one scene does not save: reloading right after the reset discards it.

### Persistence
- [ ] New career game → Ctrl+Alt+W shows all bodies. Sun, Kerbin, Mun, Minmus = Characterized; others = Unknown.
- [ ] New sandbox game → every body = Characterized; nothing is hidden in the Tracking Station or map view.
- [ ] Load `skywatch-sandbox` (created before the game mode was wired in, so it still has Career-style entries):
      **Reset to defaults** → every body Characterized, `N bodies changed`. Change scene to save it. Do this once per old dev Sandbox save.
- [ ] Set Duna to Surveyed in the DevWindow → go to the tracking station and back (scene change) → still Surveyed.
- [ ] Save, quit to main menu, reload → still Surveyed. `persistent.sfs` has a `SCENARIO { name = SkywatchScenario ... BODIES { Duna = Surveyed } }` block.
- [ ] Old save without Skywatch data loads without errors; every body gets its default state.

### Planet pack (KSP-Dev-Planets)
- [ ] New career game: the pack's extra bodies appear in the DevWindow as Unknown; nothing else breaks.
- [ ] Same game, Tracking Station: the home world is visible, even if the pack makes it a moon. The pack's Unknown bodies are hidden,
      and anything the pack hides on its own (barycenters, invisible bodies) stays hidden after **All Characterized**.
      Self-tests: no FAIL.

### Hiding bodies
Spec: `docs/specs/v0.01-hide-bodies.md`. What each visible state shows:

| Visible state | Body | Orbit line | Name | Tracking Station list | Focus | Target |
|---|---|---|---|---|---|---|
| Unknown | – | – | – | – | – | – |
| Resolved | – | yes | yes | – | – | – |
| Surveyed | yes | yes | yes | yes | yes | – |
| Characterized | yes | yes | yes | yes | yes | yes |

Use a body with no vessels at it (stock: Duna) unless the step says otherwise. Run `bash tools/lastlog.sh` after each block.
- [ ] Load `skywatch-career-early`, open the Tracking Station. Only Sun, Kerbin, Mun and Minmus (plus bodies hosting vessels) are drawn
      and listed. No orbit line, name or body for the rest. Tab/backtick cycling skips them.
- [ ] DevWindow: Duna → **R**. Without changing scene: Duna's orbit line and name appear, no body. Duna is not in the list,
      and clicking the orbit or label does not focus it.
- [ ] Duna → **S**: the body appears, Duna is in the list, it can be focused, and the stock info panel opens.
- [ ] Duna → **C**: fully visible.
- [ ] Duna → **U**: everything disappears again. If the camera was focused on Duna, it moves to the home world.
- [ ] Space Center → Tracking Station (scene change): the states set above are still applied after the scene loads.
      Hidden bodies do not flash visible first (if they do, note how long).
- [ ] Launch a vessel. Flight camera: Unknown/Resolved bodies are not drawn in the sky. Map view (M, several times):
      same rules as the Tracking Station.
- [ ] Flight, Duna → **S**: right-click/double-click on Duna offers no "Set as Target". Duna → **C**: it can be targeted.
      With Duna targeted, Duna → **S**: the target is cleared and the log has a line about it.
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
- [ ] Old save without Skywatch data (Career): opens with defaults, and bodies with vessels are revealed and logged. No errors.
