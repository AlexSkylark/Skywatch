# Architecture decisions

Short log of decisions that shape the code. Newest at the bottom. Format: date, decision, why.

## 2026-11-26 — Core library separate from the KSP layer
`src/Skywatch.Core` holds all game rules with no KSP/Unity references; `src/Skywatch` is a thin adapter.
**Why:** rules become unit-testable in seconds without launching KSP, and changes can be iterated in a
closed loop (edit → test → fix). Core targets net472 as well as net8.0 so Mono-incompatible APIs fail at compile time.

## 2026-11-26 — Ship a single Skywatch.dll
The plugin project compiles Core's source files directly instead of referencing Skywatch.Core.dll.
**Why:** one assembly is simpler for KSP's assembly loader, for other mods depending on Skywatch, and for CKAN.

## 2026-11-26 — Discovery state keyed by CelestialBody.bodyName, defaults derived from the system
Initial states come from structure (root star, home world, home world's moons) rather than stock names.
**Why:** planet-pack compatibility is a design constraint from v0.01 (see roadmap).

## 2026-11-26 — Corrupted save entries are skipped with a warning
`DiscoveryLedger.Load` never throws on bad data; it returns warnings that the scenario logs.
**Why:** a mod must never make a player's save unloadable.

## 2026-11-26 — Visibility is derived, saved state is never lowered
The player sees `min(own state, parent's visible state)` (`DiscoveryVisibility.VisibleState`); the ledger keeps
each body's own state. Reveals raise ancestors root-first so `StateChanged` never reports a moon before its planet,
and bodies missing from the ledger are registered at the reveal target.
**Why:** a moon keeps the progress it had when its parent catches up, and no rule can erase saved progress.

## 2026-11-26 — Vessel auto-reveal checks the visible state
A body hosting a vessel is revealed when its *visible* state is below Characterized, not just its own state.
**Why:** a Characterized moon of a hidden planet would still be hidden in flight; the parent must be raised too.

## 2026-11-26 — Only Career and Science hide bodies
`DiscoveryDefaults.HidesBodies`: Sandbox and any other mode (`GameModeKind.Other`: missions, scenarios,
modes from other mods) start with every body Characterized.
**Why:** hiding bodies in a mode we did not plan for is the riskier failure; an opt-in for Sandbox comes in v0.3.

## 2026-11-26 — BodyHierarchy repairs bad parent links instead of failing
Missing parents become roots, duplicates keep the first entry, cycles are cut; all reported as warnings.
**Why:** planet packs and odd configs must never crash discovery or hide a body forever.

## 2026-11-27 — MIT license
Skywatch is released under the MIT license (`LICENSE`).
**Why:** the usual permissive choice for KSP mods; lets other mods and planet packs integrate freely.
Code from other mods (e.g. ResearchBodies) can only be reused if its own license allows it under MIT.

## 2026-11-27 — The repository is the single source of truth for design docs
`docs/roadmap.md` is canonical; the design workspace keeps no copy of its own. It reads `docs/` and `CLAUDE.md`
straight from the local repository on disk, so it sees the same text as the Rider session, uncommitted changes
included; the GitHub-synced copy is only a fallback when the computer is not reachable (details in `docs/development.md`).
**Why:** two hand-synced copies drift; the code and the design must read the same text.

## 2026-11-27 — Tests gate the end of every AI turn; in-game checks report through the log
A Stop hook runs the Core tests before the assistant finishes a turn that changed Core or tests, and Debug
builds log `[SELFTEST] PASS/FAIL` lines that `tools/lastlog.sh` summarises.
**Why:** verification must not depend on the assistant remembering to run it, and the in-game test session is
the slowest loop in the project; making its results machine-readable shortens it.

## 2026-11-27 — Self-test runner is created by the scenario and triggered by scene events
`SkywatchScenario.OnAwake` adds `SelfTestRunner` (Debug only) and destroys it in `OnDestroy`. The runner auto-runs
one frame after `GameEvents.OnMapEntered` (Tracking Station, with a 300-frame fallback) or `onFlightReady` (Flight).
**Why:** the game loads scenarios inside `SpaceTracking.Start` / `FlightDriver.Start`, so a KSPAddon's `Start` has no
guaranteed order against `OnLoad`; a component added from `OnAwake` starts after `OnLoad` (same approach as
ResearchBodies). `onLevelWasLoaded*` fire before `MapView` creates orbit renderers, too early for visibility checks.
Scenario modules live on the ScenarioRunner's GameObject, which survives scene changes, hence the explicit destroy.

## 2026-11-27 — Self-test support in Core is Debug-only
`Skywatch.Core/Diagnostics` (`SelfTestResult`, `LedgerCoverage`) is wrapped in `#if DEBUG` and unit-tested like the
rest of Core; `tools/check-release.sh` verifies the Release DLL has no `[SELFTEST]` string or self-test/dev types.
**Why:** the log format is a contract with `tools/lastlog.sh` and deserves tests, but none of this ships to players.
