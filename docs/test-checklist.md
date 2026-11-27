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

- [ ] Debug build, load `skywatch-career-early`, open the Tracking Station. `lastlog.sh` → `PASS: 1`, `ledger-covers-all-bodies` listed.
      Log has `[DBG] Self-tests: auto-run in TRACKSTATION (OnMapEntered)` (if it says "running anyway", note it: `OnMapEntered` did not fire).
- [ ] Ctrl+Alt+W → **All Unknown** → **Run self-tests**: a new PASS line and `[DEV] Self-tests: ran 1 checks in TRACKSTATION`.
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
- [ ] New sandbox game → Ctrl+Alt+W shows all bodies. Sun, Kerbin, Mun, Minmus = Characterized; others = Unknown.
- [ ] Set Duna to Surveyed in the DevWindow → go to the tracking station and back (scene change) → still Surveyed.
- [ ] Save, quit to main menu, reload → still Surveyed. `persistent.sfs` has a `SCENARIO { name = SkywatchScenario ... BODIES { Duna = Surveyed } }` block.
- [ ] Old save without Skywatch data loads without errors; every body gets its default state.

### Planet pack (KSP-Dev-Planets)
- [ ] New game: the pack's extra bodies appear in the DevWindow as Unknown; nothing else breaks.

### Hiding bodies
_(added when the hiding feature is implemented)_

### Visibility rules
_Core rules exist (`DiscoveryVisibility`, `BodyHierarchy`, mode-aware `DiscoveryDefaults`), covered by unit tests.
In-game steps are added when the KSP layer uses them. Note: once the game mode is wired in, the
"New sandbox game" persistence step above changes — Sandbox will start with every body Characterized._
