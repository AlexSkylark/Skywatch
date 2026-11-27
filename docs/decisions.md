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

## 2026-11-27 — Orbit lines and map nodes are hidden by Harmony vetoes; the scaled mesh by record/restore
Orbit line: prefix on `OrbitRenderer.DrawOrbit` that turns `OrbitLine.active` off and skips the original for bodies
without an orbit. Icon, name label and AN/DN/Ap/Pe nodes: postfix on `OrbitRenderer.CanDrawAnyIcons`. Both read a
per-body presentation cache (`PresentationCache`) filled from Core's `BodyPresentation`. The scaled mesh is hidden by
disabling the enabled `ScaledSpaceFader`, `AtmosphereFromGround` and `Renderer` components under `scaledBody` and
re-enabling exactly those on restore.
**Why:** the game recomputes these every frame (`DrawOrbit`, `MapNode.NodeUpdate`, `ScaledSpaceFader.Update`), MapView
rewrites `drawMode` on map entry and Kopernicus writes `drawMode`/`drawIcons` every frame, so a one-shot apply does not
stick and writing those fields races Kopernicus. A veto lets the game decide and only says "no" for hidden bodies, so
removing it restores exactly what the game would show ("restore, never force") and nothing flashes. The mesh has no
single method to veto (Kopernicus' `SharedScaledSpaceFader` has its own `Update`). `DiscoveryInfo.SetLevel`, the lever
ResearchBodies used, was rejected: it changes body names everywhere and the KnowledgeBase, and is not saved per game.

## 2026-11-27 — The Tracking Station body list does not exist; the spec row was dropped
KSP 1.12's Tracking Station lists vessels only (`SpaceTracking.buildVesselsList`). Bodies appear as map icons, orbit
lines and meshes, already covered. `BodyPresentation` has no `Listed` flag.

## 2026-11-27 — Focus and targeting are guarded at the funnel methods, fail-open, at low Harmony priority
Focus: prefix on `PlanetariumCamera.SetTarget(MapObject)` that redirects a non-focusable body to the current target,
the active vessel or the home world, plus removing such bodies from `PlanetariumCamera.targets` (Tab, double-click)
and re-inserting them at their original position. A second prefix on `PlanetariumCamera.SetTarget(CelestialBody)`
ignores such requests: that overload (Tracking Station icon click) looks the body up by name in `targets`, and with
the body removed the stock fallback dereferences the missing active vessel (NullReferenceException found in game). Targeting: prefix on `FlightGlobals.SetVesselTarget` that refuses
bodies below Characterized (null always passes), postfixes that drop "Set as Target"/"Focus" from the context menu,
and a safety net that clears a blocked target on `OnTargetObjectChanged` (next frame) and on every apply.
Every patch catches its own exceptions and lets the game's logic run; a body missing from the cache is never blocked.
Prefixes use `Priority.Low`. `PatchRegistry` logs `Patched <method>` or an error for each target at startup.
**Why:** every stock focus path ends in `SetTarget(MapObject)` and every stock target path in `SetVesselTarget`; a
prefix acts before the game posts "Focus: name". An exception in a Harmony prefix reaches the caller and would break
targeting of vessels too, so fail-open is mandatory; showing too much is the safer failure. Harmony 2 skips later
prefixes when one returns false, so ours runs late to avoid cutting other mods' patches. The startup lines make a
failed patch visible in a player's log. Side effect accepted: a body removed from `targets` no longer occludes the
sun flare.
**Known limit (revisit in v0.8, interop):** mods that write `Vessel.targetObject` directly (not verified: MechJeb, kOS)
can target a hidden body until the next apply; the stock saved-target restore on vessel load does this too
(`Vessel.Load`), and the apply clears it.

## 2026-11-27 — Targetability self-tests read the guard decision plus "patch installed"
The game has no read-only targetability flag for bodies (`SetAsTarget.CheckAvailable` is true for any body,
`CelestialBody.GetTargetingMode` is global). The checks read `TargetGuard.Allows` and confirm with
`Harmony.GetPatchInfo` that the `SetVesselTarget` patch is installed; a FAIL on "target" says the check is weaker.
**Why:** actually calling `SetVesselTarget` would break the read-only rule of self-tests (screen message, events, and
a real target change if the guard were broken). The other elements are observed from game objects; an element that
is off where it should show counts as a failure only when Skywatch is the one keeping it off, because the game and
planet packs hide things on their own (distance fade, map filters, barycenters).

## 2026-11-27 — Visibility is applied in every scene with a save and fully restored when the scene ends
`VisibilityController` (added by the scenario like the self-test runner) applies on Start, so the cache is filled
before anything is drawn, and again on scene ready, map entry, state changes, SOI changes and vessel creation, at
most once per frame. On destroy it clears the cache and restores every mesh and camera target it touched.
**Why:** the scaled bodies and the camera target list outlive scenes and saves; restoring at the end of each scene
guarantees nothing hidden in one save leaks into another, and re-applying at Start costs one batch per scene.
The mesh is shared by all scenes, so a hidden body is also absent from the Space Center sky.

## 2026-11-27 — Body names renamed by Kopernicus `cbNameLater` are treated as stable
Kopernicus renames bodies once while the system loads (`NameChanger.Start`), before the main menu, so `bodyName` is
final before any save loads. Known limit: if a player changes a pack's `cbNameLater` between sessions, the old ledger
entry is orphaned and the body starts at its default state (vessels there still reveal it). No migration in v0.01.

## 2026-11-27 — Body context menus are filtered before they are built
Prefix on the `MapContextMenu` constructor (see the inlining entry below) removes "Set as Target"/"Focus View" for bodies where Skywatch blocks them, and a
prefix on `OrbitTargeter.SetMenuMode` does not open the menu at all when both are blocked (Resolved). The
`CheckAvailable` postfixes stay for menus already open when the state changes.
**Why:** found in game: hiding an option through `CheckAvailable` left an empty popup (Resolved) or a full-size menu
with one button (Surveyed). Removing the option was not enough either: `PopupDialog` gives every dialog a fixed minimum
height (`MultiOptionDialog` default rect 300x100, applied as `LayoutElement.minHeight`), so a postfix on the same
constructor unsets that minimum when options were removed; `MapContextMenu.UpdatePosition` re-anchors from the new size.
Alex chose shrinking the menu over showing "Set as Target" disabled.
Note for testing: stock only adds the `OrbitTargeter` (and therefore any body menu in flight) when patched conics are
unlocked (`Vessel.AttachPatchedConicsSolver`); in Career that is Tracking Station level 2.

## 2026-11-27 — Never patch one-line wrapper methods; patch the method that does the work or its event-driven caller
`MapContextMenu.Create` (`return new MapContextMenu(...)`) was patched and logged as installed, but never ran in game:
the Mono JIT inlines such wrappers into their callers, so Harmony's detour is bypassed. The option filter moved to the
`MapContextMenu` constructor. `PlanetariumCamera.SetTarget(CelestialBody)` (`return SetTarget(body.name)`) has the same
risk, so the Tracking Station icon click is also guarded at `SpaceTracking.onCBIconClicked`, which is invoked through an
event delegate and cannot be inlined.
**Why:** "Patched X" only proves the detour exists, not that callers reach it. Before patching, check the target's size;
for tiny methods, patch a non-inlinable target and confirm in game with a Debug log line that the patch actually runs.

## 2026-11-27 — Only the home world's most prominent moon starts Characterized
In Career and Science, `DiscoveryDefaults` gives Characterized to the root star, the home world and the home world's
moon with the largest apparent diameter seen from the home world (radius ÷ semi-major axis, computed in Core from
values the KSP layer passes in `BodyDescriptor`). A tie goes to the moon that comes first in the body order. The other
home moons start Unknown (not Resolved, which would already show name and orbit). Sandbox and other modes still start
everything Characterized. Bodies already in the ledger keep their saved state (saved state is never lowered), so old
saves keep a home moon that was Characterized; **Reset to defaults** applies the new rule.
**Why:** early progression gets a nearby first goal (the level-1 Observatory's first discovery, which also teaches the
loop) before any interplanetary trip; the rule is structural, so planet packs need no hardcoded names. A fixed
threshold on apparent size was rejected as arbitrary: depending on the system it could hide every home moon or none.
This replaces the "home world's moons start Characterized" part of "Discovery state keyed by CelestialBody.bodyName,
defaults derived from the system" (2026-11-26); that entry is left as written.

## 2026-11-27 — The v0.01 Observatory window opens from the stock toolbar; the KSC building comes in v0.1
A stock application launcher button in the Space Center and Tracking Station toggles the Observatory window. The
window component is added by `SkywatchScenario.OnAwake` (like `VisibilityController`), so it exists only with a
save loaded and starts after `OnLoad`. No button in Flight or the Editor. It ships in Release builds.
**Why:** a clickable KSC building needs the Observatory facility itself (model, levels, upgrade costs), which is
v0.1 work; the toolbar is cheap and every player knows it. Flight has nothing to observe until telescope parts (v0.2).

## 2026-11-27 — The Observatory catalog is read-only and lists only what the map shows
The window lists every body whose visible state (`DiscoveryVisibility.VisibleState`) is Resolved or above, as a
tree under its parent, siblings ordered by semi-major axis (ties keep `FlightGlobals.Bodies` order), with the
body's role (Star / Planet / Moon, structural). It never shows Unknown bodies, counts or placeholders that include
them, or the raw ledger state. The filter, tree, order and role live in Core (`ObservatoryCatalog`), with tests;
the KSP layer reads body data only for entries Core returned. No actions and no surface data in v0.01.
`ObservationCapability` is not used yet: in v0.1 the KSC Observatory becomes one `IObservationProvider` shown by
this window, not the window itself.
**Why:** the window is the easiest place to spoil discovery (a "2 moons" label would reveal the hidden home moon),
so the rule that decides what may be listed must be one tested function, not UI code. Listing exactly what the
map presents keeps one notion of "known". Keeping the instrument separate from the view lets the Observatory,
v0.2 telescopes and CactEye optics share the window.

## 2026-11-27 — IMGUI for the Observatory window until the full-screen UI
The v0.01 window is an IMGUI window with the game's skin, like the DevWindow, with input locks while the mouse
is over it. Revisit if the `/feature` research finds a blocker (UI scale, click-through), and in v0.6, when the
roadmap plans a new full-screen Observatory UI.
**Why:** IMGUI is the shortest path for a small list window and needs no prefab or asset bundle; a uGUI window
would be rewritten anyway in v0.6.

## 2026-11-27 — Surveyed reveals an observation profile, not a biome count (v0.1)
Surveyed shows a classification code (type letter R/G, size digit on a log2 scale relative to the home world,
home = 5, suffixes for atmosphere and ocean) with a plain-language translation and a legend, plus the prominent
biome with its rounded area share. Biome count and any "surface variety" scale were dropped. The roadmap's
Surveyed line changes accordingly. Spec: `docs/specs/v0.1-body-profile.md`; nothing of it ships in v0.01.
**Why:** a biome count is neither realistic nor immersive. Every variety scale tried needed an arbitrary threshold,
was skewed in stock, or depended on hidden bodies; the prominent biome alone gives the "we observed it" feeling.
A size scale relative to the home world with doubling steps needs no hand-picked thresholds and works in planet
packs. The profile is derived, never saved, so it can be tuned later without breaking saves.

## 2026-11-27 — Observatory toolbar button: removed by us on every scene end
`ObservatoryWindow` adds its `ApplicationLauncher` button once (now if `ApplicationLauncher.Ready`, else on
`onGUIApplicationLauncherReady`, behind one null guard) for `SPACECENTER | TRACKSTATION`, and removes it on
`onGUIApplicationLauncherUnreadifying` and in `OnDestroy`. The window is not drawn while the launcher is hidden
(`ApplicationLauncher.Ready` false: a KSC facility screen is open).
**Why:** the launcher is `DontDestroyOnLoad` and never removes mod buttons on scene change, it only hides them; a
button left registered comes back as a duplicate in the next scene (same pattern as SCANsat). The self-test counts
buttons from the game (`Resources.FindObjectsOfTypeAll<ApplicationLauncherButton>()` with our icon, plus
`ApplicationLauncher.Contains`), so no weaker bookkeeping check was needed.

## 2026-11-27 — Observatory input lock only while the mouse is over the window, never KSC_UI with TIMEWARP
While the mouse is over the (scaled) window: Space Center `KSC_FACILITIES | CAMERACONTROLS`, Tracking Station
`MAP_UI | CAMERACONTROLS | TARGETING`, under one lock ID; removed when the mouse leaves, the window closes, on
`onGameSceneLoadRequested` and in `OnDestroy`.
**Why:** stock checks only `EventSystem.IsPointerOverGameObject` (uGUI), so IMGUI clicks pass through to buildings
and the map; locks are the only guard, and stock never clears them on scene change, so a leaked lock would freeze
KSC clicks. `SpaceCenterMain` pauses time when `KSC_UI`, `KSC_FACILITIES` and `TIMEWARP` are all locked. Known
limit: IMGUI cannot stop uGUI elements under it (vessel list, Quit button); the window opens on the right side.

## 2026-11-27 — Observatory window follows the UI scale through GUI.matrix
The window draws under `GUI.matrix` scaled by `GameSettings.UI_SCALE`; the input-lock hit rect uses the same scale.
The matrix also scales the stored position, so when the scale changes the rect is converted to keep its top-left
corner on the same screen point, then clamped to the screen (found in game: the window jumped on a scale change).
**Why:** IMGUI ignores the game's UI scale. No reference mod uses `GUI.matrix` (Kopernicus scales its rect and each
font size by hand); Alex chose to try the single-point matrix first and fall back to the Kopernicus method if text
blurs or clicks miss in game.

## 2026-11-27 — A body is a star if the game flags it or it has a star shader
`ToDescriptor` sets `IsStar` from `CelestialBody.isStar` or a `SunShaderController` under `scaledBody`
(inactive children included). Roots count as stars in Core either way.
**Why:** no game code assigns `isStar` (it comes from the prefab), and Kopernicus treats a body with a
`SunShaderController` as a star even when its config omits `isStar`; the shader is a stock type, so no Kopernicus
reference is needed.

## 2026-11-27 — Placeholder art; display names without gender markers
The toolbar icon is drawn in code (a ring with a dot) unless `GameData/Skywatch/Icons/observatory` exists. Alex's
rule for now: every graphic asset is a placeholder. Body names come from `displayName.LocalizeRemoveGender()`, as
in stock UI and ResearchBodies.

## 2026-11-27 — Research recorded for later versions (no code now)
- **KSC Observatory building (v0.1):** stock buildings are `SpaceCenterBuilding` subclasses that override
  `OnClicked()` (`EnterBuilding` calls it); `OnClick` fires after the stock scene switch starts. ResearchBodies
  injected its own facility and building (`Observatory.cs`), but that file is "All Rights Reserved": ideas only.
- **Pack-hidden bodies (v0.8):** Kopernicus keeps `"barycenter"`, `"selectable"`, `"invisibleScaledSpace"` in a
  `Kopernicus.Components.StorageComponent` on the body's GameObject, readable by reflection (`Has`/`Get`; never the
  `CelestialBody` extension methods, which add the component). Without Kopernicus the component does not exist.
  Barycenters also have an inactive `scaledBody`.
