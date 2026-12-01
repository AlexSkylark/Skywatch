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

## 2026-11-28 — Discovery is realistic underneath and simple on top (v0.1)
Physics decides what is possible; the player sees three actions (Survey, Observe, Study), their cost and duration,
a one-sentence reason when one is not possible, and a short report after every activity. One pair of numbers is
visible: a known body's magnitude (now, and at its next closest approach) against the instrument's reach. Chances,
formulas, bonuses and distances stay hidden (the player guide may explain them). No number is ever shown for a
body that is still Unknown. Design and numbers: `docs/roadmap.md`, "Discovery loop".
**Why:** a dense realistic model shown as-is reaches only part of the player base; hidden, it still makes the sky
behave consistently (oppositions, faint bodies needing telescopes) while a casual player can play by reading the
buttons. Showing nothing at all would make outcomes feel random, like ResearchBodies' blind draws.

## 2026-11-28 — One attribute: apparent magnitude against the instrument's reach
`m = −2.5·log10((θ/10″)² · (a / d)²)`, θ = radius / distance to the observer, d = the body's distance to its star,
a = the home planet's orbit radius (so rescaled planet packs behave like stock). Stars are always visible. The reach
is a hard maximum for every action. Survey chance inside the reach: `0.5 + 0.225·margin`, capped at 0.95
(margin = reach − magnitude); +1.5 margin for a moon of a Characterized planet, which never lifts a body above the
reach. Observe and Study have no roll; the margin scales their duration (1× from 2 below the reach, 2.5× at it).
**Why:** magnitude already includes apparent size, so a second attribute (apparent diameter against resolution)
changed almost no outcome in stock and doubled what the player must learn; it was dropped. A hard maximum makes the
displayed reach mean exactly what it says, like an RPG stat; the earlier curve (50% at the limit, chances above it)
contradicted it. Higher magnitude = fainter is the real convention and reads naturally next to "reaches magnitude N".
Albedo, phase and star luminosity are not modelled in v0.1 (parking lot).

## 2026-11-28 — Three stages, three activities; Resolved means "orbit determined"
Survey (Unknown → Resolved; candidates: parent visible Surveyed or above, in the surveyed region, within reach),
Observe (Resolved → Surveyed) and Study (Surveyed → Characterized, one science result, not repeatable per situation
or biome).
Durations: Survey 4 days; Observe 6 days × margin factor; Study 30 days × √(orbital period / home planet's year),
at least 10 days, × margin factor (an optional safety cap in settings, off by default); all ÷ speed. The vessel rule
of v0.01 stays a shortcut to Characterized. A known body's next closest approach is predicted analytically from
orbital periods. Bright planets stay hidden at the start: in the fiction they are wandering lights whose orbits are
unknown, and reports say so.
**Why:** each stage has one action and the hidden home moon walks the player through all three. Durations grow
with depth (find < observe < study) and with distance without a hard ceiling that would flatten outer planets in
packs; the square root keeps them playable. The analytic prediction is cheap and pack-safe, unlike propagating
orbits over hundreds of days. By our own magnitudes Moho, Eve, Duna and Jool would be naked-eye objects; the
"orbit determined" fiction keeps the premise without changing a rule.

## 2026-11-28 — Surveys confirm up to the instrument's capacity, brightest first, with a hint
Each eligible body rolls independently (seed saved at the start, stable hash of the body name, never
`string.GetHashCode`; evaluated with positions at the end). An instrument confirms at most its confirmation capacity
per survey (KSC: its level), brightest first; the report says how many more were detected without time to confirm,
and mentions faint signals when an eligible body failed its roll or was up to 2 magnitudes beyond the reach. The hint
never names a body or gives a number.
**Why:** detecting six to eight moons at once (planet packs) flattens every discovery into a list; a capacity tied to
the level is easy to explain ("confirms up to N objects per survey") and is a real level effect. Brightest first is
predictable and matches the fiction (follow-up time goes to what is easiest to confirm). The hint is true in game
terms and nudges the player to retry, wait or upgrade.

## 2026-11-28 — One sky with sectors, plus the surroundings of the instrument's system
The only sky in the UI is the home world's: 8 sectors of 45° of ecliptic longitude (plane of the home planet's
orbit, fixed in space). Every instrument can survey the surroundings of the planetary system whose sphere of
influence it is in (the KSC: the home planet and its moons). Instruments inside another planet's sphere of influence
survey only that planet's surroundings. Level 1 surveys only the surroundings; sectors unlock at level 2.
**Why:** a sky per instrument would mean a sky strip per telescope and sectors whose meaning changes; positions
still matter, but only in the hidden magnitude. The home "near field" becomes the KSC case of a general rule. At
level 1 nothing outside the home system is within reach, so a sector choice there would be a false choice.

## 2026-11-28 — Instruments: one thread each, groups, the observer's position as input
`IObservationProvider` / `ObservationCapability` describe an instrument by reach (limiting magnitude), speed,
confirmation capacity and the activity types it can run; the range in metres is dropped (aperture may stay as
information; v0.2 telescopes derive their reach from it). Each instrument runs one activity at a time. An activity
holds a list of instruments, able to do that activity in the same region: speeds add up, reach and capacity are the
best member's (computed from each member's position), never summed. Core rules take the observer's position as an
input. In v0.1 the only instrument is the KSC Observatory and the list has one entry, but the save format and the
Core rules already have this shape.
**Why:** constraint 1 (telescope is an abstraction): Skywatch parts, CactEye optics and ground bases only declare
numbers. Summing capacity or reach would let groups bring back the flood of discoveries or let weak instruments
imitate a large one; telescopes help through speed, parallel threads and position instead. Shaping the save and the
rules now avoids a migration in v0.2.

## 2026-11-28 — Time is free, attempts are paid
In Career every activity costs funds when it starts (Survey 1,000 / 1,500 / 2,000 by level, Observe 1,000, Study
2,000). Science mode: activities cost only time and levels cost science (100 / 400). Defaults in `Settings.cfg`.
**Why:** KSP has free time warp, so durations are not a cost and "wait for the opposition" would mean nothing; paid
attempts turn knowledge of the sky into savings (rotating through all sectors works, but costs eight surveys).
A free first survey was considered and dropped: rewards make the first discovery worth its cost, and the flag would
add save state and old-save cases for a gesture.

## 2026-11-28 — Discovery rewards are reputation and science, scaled by the body's science value, paid per stage
No funds reward. Each body has a total science reward and a reputation reward, both proportional to the science
value the game already gives that body (the per-body science multipliers that stock defines and planet packs set
through Kopernicus; which value exactly is research). Paid as the body advances: Resolved, the reputation and 10% of
the science; Surveyed, 30%; Characterized, 60% (defaults in `Settings.cfg`). Career gets both; Science mode gets the
science. Stages reached through the vessel rule pay nothing from Skywatch. If a body has no science value (odd
configs), a default factor is used. This replaces "one science result without multipliers" in the roadmap's Surveyed
line: the result is single (not repeatable per situation or biome), but scaled by the body.
**Why:** discovering is prestige and data, not money, and stock already works this way (funds buy missions; science
and reputation come back, and reputation brings better contracts). Scaling by the game's own science values puts
discovery on the progression the game and planet-pack authors already balanced, with no new table to tune. Paying per
stage rewards every action, not only the last one. Withholding the stage rewards on the vessel shortcut keeps it a
choice (faster, but without the observation science) instead of a way to earn twice.

## 2026-11-28 — Observatory levels are Skywatch's own; the KSC building moves to v0.3
Levels 1–3 are bought from the Observatory window (Career: 75,000 / 300,000 funds; Science mode: science). Not tied
to the Tracking Station. The window keeps opening from the stock toolbar in v0.1; the clickable building
(`SpaceCenterBuilding.OnClicked`, researched earlier) is v0.3 work. This replaces "the KSC building comes in v0.1"
in the 2026-11-27 entry on the v0.01 toolbar button; that entry is left as written.
**Why:** levels carry the gameplay and need no art; injecting a building into the KSC scene is the riskiest piece of
v0.1 and adds nothing to the loop. Stock Science mode has no facility upgrades, so a stock facility level could not
gate anything there.

## 2026-11-28 — Offered contracts that reference a body below Characterized are withdrawn
Valid from the first day of a new game (the hidden home moon is already hidden in v0.01). Accepted contracts are
never touched. The rule lives in Core; how the KSP layer finds the bodies a contract references and withdraws it
without a penalty is research for `v0.1-contract-filter.md`. (ResearchBodies matched body names in parameter
titles; ideas only.)
**Why:** Characterized is the only state where a vessel can target the body, so a contract about anything less is
unplayable or a spoiler.

## 2026-11-28 — v0.1 ships in three playable slices; documentation grows with them
1 Surroundings (`v0.1-survey-surroundings.md`), 2 Observe and study (`v0.1-observe-study.md`,
`v0.1-body-profile.md`), 3 The sky (`v0.1-sky-sectors.md`); the contract filter in parallel. Each slice adds its part
of the player guide (`docs/guide.md`) and settings reference (`docs/settings.md`). The profile spec keeps its rules:
Surveyed is reached by Observe, and the full biome list is not in v0.1.
**Why:** the design grew past what one early-alpha step can carry; each slice can be built, tested in game and
judged on its own. Writing the guide alongside the rules is a check: a rule that needs more than two sentences to
explain is too complex for the game.

## 2026-11-28 — Surveys evaluate observable targets in regions, not bodies in sectors
Core's survey rules work on observable targets (id, kind, discovery state, eligibility, region at a time, magnitude
seen from an observer) and on regions (does this target lie in me at this time). In v0.1 the only target kind is the
celestial body and the region kinds are a planetary system's surroundings and an ecliptic-longitude sector. Spec:
`docs/specs/v0.1-survey-surroundings.md`, "Shaped for later versions".
**Why:** checked against the later roadmap. Deep-sky anomalies (v0.4) are not celestial bodies (no orbit, parent or
sphere of influence, a state of their own), and the sky map (v0.6) needs two-dimensional regions; rules written for
bodies in longitude bands would have to be rewritten then. Written this way, both are new kinds under the same rules.
Left for later, recorded in the roadmap: a reach per observation type (radio, v0.5) and gradual science (v0.4).

## 2026-11-28 — Discovery science is anchored to one remote reading per body
A body's science value `S` is its in-space-high science multiplier (`InSpaceHighDataValue`, stock and Kopernicus
`ScienceValues`); the total discovery science of a body over its three stages is `15 × S` (paid 10 / 30 / 60%),
multiplied by the game's science gain difficulty setting. Reputation stays `3 × S`. Both bases live in `Settings.cfg`.
**Why:** a new science source must follow the game's own progression instead of speeding it up. 15 is the base value
of the stock infrared telescope, the only stock experiment that observes from afar, so a body's whole discovery is
worth one remote reading in high orbit of it, a small part of the science the player collects there anyway. Tech tree
mods (Community Tech Tree adds 82 nodes and about 158,000 science to the stock tree's 63 nodes and 18,468; QUARTIX
replaces the tree) change costs, not how science is earned, so anchoring to stock experiments keeps the proportion
in any tree. The in-space-high multiplier is the one that scales remote observation; `RecoveryValue` was the earlier
candidate. Stock per-body multipliers live in the solar-system prefab, not in config files: confirm them in game
(DevWindow **Log survey odds**) before final balancing in slice 3.

## 2026-11-28 — Survey completion: end-time positions, a stock alarm, three places for the report
- **Positions:** the KSP layer computes every distance at the activity's end time from `CelestialBody.getTruePositionAtUT`
  in one pass and hands Core plain distances. Not `getPositionAtUT`, which mixes the future time with the parent's
  current position (wrong for moons; ResearchBodies has this bug). Instruments on a body observe from its centre.
- **Warp:** starting an activity creates a stock `AlarmTypeRaw` alarm with "kill warp" and its message off; its id is
  saved and it is deleted on cancel or completion. Completion never depends on it.
- **Money:** activities are charged at the start with `Funding.AddFunds(-cost, TransactionReasons.Progression)`;
  rewards use `Progression` too (as stock world firsts and ResearchBodies), so strategies can affect them. Both
  rewards are multiplied by the difficulty gain settings. Science mode is `Funding.Instance == null` with R&D present.
- **Report:** a screen message, an entry in the stock message app ("Survey complete", like stock point-of-interest
  discoveries) and the full text in the Observatory's Observation log.
- **Settings:** read from `GameDatabase.GetConfigNodes("SKYWATCH_SETTINGS")` (ModuleManager patches apply; never
  `ConfigNode.Load`), parsed in Core with the invariant culture.
**Why:** evaluating at the end time makes a late notice (warp, scene change, load) give the same result; one pass
keeps all positions in one frame. A survey may end while the player is in flight or warping: the alarm stops warp
and the message app keeps a notice until it is read, where a screen message alone would be missed. The KSC's surface
position at a future time would need the planet's rotation for a difference that only matters for its own moons.
KSPedia pages are possible only as a Unity-built asset bundle (no config format); recorded for the documentation plan.

## 2026-11-28 — Report text uses seeded variants with a light Kerbal touch
Survey reports pick each body line and closing from small variant sets (3 plain, 2 Kerbal), chosen by a stable hash of
the activity seed. Core decides the indices and the Kerbal caps; the strings stay in the layer.
**Why:** variety without randomness on reload; immersion based on how real surveys find moving objects (a point that
shifts between exposures, then follow-up positions); humour is capped so the log stays readable.

## 2026-11-28 — Report order and variant inputs live in Core and in the save
`ReportRules` decides the line order (brightest first; a parent only moves ahead of its own moon) and the variants.
Each report saves the activity seed, and each line its margin and whether the parent is a star. Sentences restricted
to plain variants are hashed among the plain ones only.
**Why:** the text must not change on reload, and sorting by depth would have put faint bodies ahead of unrelated
brighter ones. Advancing through all five variants would have favoured the first plain one.

## 2026-11-28 — In-game tests run through a separate test driver
`tools/autotest.sh` starts KSP with a development-only plugin (`src/Skywatch.TestDriver`, never shipped) that creates
its own `autotest-*` saves, calls the same methods the mod's buttons call, checks the game state, takes screenshots and
quits. The mod only grants it `InternalsVisibleTo`.
**Why:** manual runs cost too much development time. Driving from inside the game is deterministic (fixed game seeds)
and does not depend on screen coordinates; a separate assembly also tests the Release build unchanged.

## 2026-11-28 — Observe and Study: reach checked at the start, no roll, duration fixed then
Observe and Study start only when the body is within reach now; the margin at the start fixes the duration and nothing
is re-checked at the end. Margin factor: 2.5× at the limit, falling linearly to 1× at 2 magnitudes below the reach.
Costs are flat (1,000 / 2,000 funds in Career at every level); levels make them faster, not cheaper. Spec:
`docs/specs/v0.1-observe-study.md`.
**Why:** a started activity that can still fail at the end would be a hidden roll, which the roadmap rules out for these
two steps. The player already pays for the risk in time near the limit; the closest-approach line tells when to wait.

## 2026-11-28 — A moon advances only when its parent is visible at the stage it would reach
A moon can be Observed only when its planet is visible Surveyed or above, and Studied only when it is Characterized;
the reason names the planet's step. Stars and roots always pass.
**Why:** visibility is capped by the parent, so advancing a moon ahead of its planet would charge the player for a
result that does not show. It also keeps the order of the fiction (the planet's orbit is charted before its moons').

## 2026-11-28 — Study duration uses the body's own orbital period
`max(30 days × √(P / Y), 10 days) × margin factor ÷ speed`, with `P` the body's own period around its parent (a moon's
around its planet), `Y` the home planet's year; an invalid `P` uses `Y`. Most moons take the 10-day minimum.
**Why:** studying a moon means following it around its planet, which is quick; using the planet's period would make
every moon of an outer planet as slow as the planet without a physical reason, and moons are already gated by the
planet's own Study.

## 2026-11-28 — The Study's science is a stock science subject; Observe uses AddScience
The Characterized share is recorded as one `ScienceSubject` per body (experiment `skywatchStudy`, no part), titled
"Observatory study of <body>", with its cap equal to the amount Core computes from the settings; a body pays at most
what its subject has left. The Surveyed share is added with `AddScience`, like the Resolved share. If no clean way to
credit a subject without a vessel exists, the Study falls back to `AddScience` and that is recorded here.
**Why:** the Study is described as "one science result"; putting it in the R&D archive makes it one, and the subject's
cap enforces "not repeatable" with the game's own bookkeeping. The amount stays Skywatch's (one source of truth in
`Settings.cfg`), and a later CactEye integration can check the same subject to avoid double science (v0.8).

## 2026-11-28 — One activity per instrument across kinds; activities whose target moves on are stopped
Survey, Observe and Study share the instrument's single thread: a running Study blocks surveys. A body is the target of
at most one activity. If the target's state changes by other means during Observe or Study (vessel rule, DevWindow,
another mod), the activity is stopped at once: no refund, no reward, a short log entry.
**Why:** the thread rule is the instrument model of 2026-11-28; telescopes (v0.2) add threads instead of queues.
Letting a stopped activity run to its end would hold the instrument for nothing and pay for a stage already reached.

## 2026-11-28 — The next closest approach: alignment around the lowest common ancestor, magnitude from real positions
Core picks the two bodies whose motion dominates the distance (the children of the lowest common ancestor of the
observer and the target) and predicts their next alignment from periods and current longitudes, or the next periapsis
when one body orbits the other. The KSP layer computes the magnitude at that time with `getTruePositionAtUT`. Shown as
"best: magnitude M in N days" or "near its brightest"; never for Unknown bodies.
**Why:** analytic and pack-safe, as decided; computing the magnitude from real positions keeps the displayed number
true for that date even when eccentricity shifts the real minimum by a few days. Moons of other planets follow their
planet's alignment, which is what makes them brighter in reality too.

## 2026-11-28 — Observe reports store the profile they showed
An Observe report saves the profile values it displayed (code inputs, prominent terrain and share, flags); the body
details always derive the current profile.
**Why:** a report is a record and must read the same on reload; the profile itself stays derived and unsaved, as
decided on 2026-11-27, so the scale can still change without breaking saves.

## 2026-11-28 — The study subject keeps science before the difficulty multiplier
The subject `skywatchStudy@<body>InSpaceHigh` is registered with `GetExperimentSubject` only when absent; its cap is the
amount Core computes **without** the science gain multiplier, and Skywatch writes `science` and `scientificValue` itself,
then adds `paid × multiplier` with `AddScience(Progression)`. The title is set again in every scene. This adjusts the
2026-11-28 entry on the Study's science ("cap equal to the amount"); that entry is left as written.
**Why:** the R&D archive applies the multiplier to a subject's science and cap when it shows them, so storing the
multiplied amount would apply it twice. `SubmitScienceData` was rejected: without a vessel it still raises the event that
completes "science from space around X" contract parameters, and it cannot use the `Progression` reason. The game
rebuilds subject titles from their ids on load.

## 2026-11-28 — The alignment prediction is corrected with the real longitudes
The first estimate uses mean motions; Core then re-reads both longitudes at the estimated time and corrects it a few
times.
**Why:** on eccentric orbits the longitude drifts from the mean by up to about twice the eccentricity, enough to miss the
accepted error of 5% of a synodic period.

## 2026-11-28 — Known: the R&D science archive lists every body
The archive (`RDArchivesController`) builds its body list from the system prefab, whatever the discovery state, with name
and icon. Skywatch does not change it in this slice; it belongs to the visibility work.
**Why recorded:** it is a leak of hidden bodies, including the hidden home moon.

## 2026-11-29 — All discovery science of a body goes into one observing campaign
The Resolved, Surveyed and Characterized shares are credited to one stock science subject per body, the **observing
campaign** (experiment `skywatchCampaign`, no part, title "Observing campaign of <body>"). Its cap is the body's whole
discovery science, `scienceBase × S`, before the difficulty multiplier (as decided on 2026-11-28 for the study subject);
each share credits at most what the subject has left, and the player receives it times the multiplier with
`AddScience(Progression)`. The subject is created on the body's first payment, normally when a survey resolves it. The
survey's Resolved payment (slice 1) moves into it; its report does not change. No backfill for bodies advanced earlier
(development saves only). This replaces "The Study's science is a stock science subject; Observe uses AddScience"
(2026-11-28) and the `skywatchStudy` id of the entry that adjusts it; both are left as written.
**Why:** found while testing: with only the Study in the R&D archive, a third of what the Observatory earned was missing
from where players check their science. One entry per body that fills 10% / 40% / 100% shows the progress of a body's
discovery and enforces "not repeatable" for every stage. "Observing campaign" is the astronomers' term for a series of
observations of one object over time, and it stays true when v0.2 telescopes contribute to the same body; a name with
"Observatory" or a stage name ("study") would not.

## 2026-11-29 — The contract filter reads fields and text, judges by the visible state, and fails open
An offer is removed when any body it references is visible below Characterized. References come from the celestial-body
fields of the contract and its parameter tree, and from a whole-word, case-sensitive scan of its visible text for the
names of hidden bodies (known names masked first). The visible state is used, as in the vessel rule. A contract whose
references cannot be read is kept. A setting (`filterContracts`) turns the filter off. Spec: `docs/specs/v0.1-contract-filter.md`.
**Why:** fields are exact for stock contracts but miss mods that keep a body elsewhere, and a hidden name in an offer's
text is a spoiler by itself; ResearchBodies relied on titles alone. A Characterized moon of a hidden planet is still
hidden on the map. Failing open keeps Mission Control working when a mod's contract cannot be read; a leaked offer costs
less than a broken screen.

## 2026-11-29 — Removed offers leave no trace; rejecting before the offer is preferred
Removal must cost nothing (reputation, funds, science, decline counters), show nothing (messages, Mission Control's
archive) and leave nothing (spawned vessels, waypoints, save entries). If the generator can refuse a contract before it
is offered, the filter acts there; removing at the offer is the fallback and the net for other mods' contracts. Instead
of a message per removal, the Study report (Career) says once: "Mission Control can now plan missions to <body>."
**Why:** an archived offer shows its title, which names the body; a rescue vessel spawned at a hidden body would trigger
the vessel rule and characterize it. Refusing at generation also lets stock fill the slot with another contract. One
line at the Study tells the player why new contracts appear, without pointing at what was hidden.

## 2026-11-29 — The R&D science archive leak is its own v0.1 item
The archive listing every body (known since 2026-11-28) is not part of the contract filter. It gets its own item in
v0.1 with the rule written now: the archive lists a body only when it is visible Resolved or above (its name is
known), which keeps observing campaigns visible from the first payment.
**Why:** it is a visibility problem in a stock UI, with research and tests of its own (the archive's body list, its
filters), and nothing in common with contract generation. Keeping it apart keeps the contract filter small.

## 2026-11-29 — Candidates are refused in a postfix on Contract.Generate; existing offers are withdrawn and removed
New contracts are refused by a postfix on the static `Contract.Generate` (the end of every stock generation path): the
candidate is unregistered and told its generation failed, then the result becomes null, so the game tries another.
Existing offers (loaded saves, ledger changes, other paths) are swept on the next frame: `IgnoresWeight`, `Withdraw()`,
removal from `ContractSystem.Contracts`, `onContractsListChanged`. Stock has no veto event. Contract systems exist only
in Career.
**Why:** a withdrawn contract never reaches the finished list (the only one Mission Control's archive reads), costs
nothing, and removed at once is not saved. Without `IgnoresWeight` stock would lower saved offer weights for seen offers.
`Unregister` removes waypoints and `GenerateFailed` the rescue kerbals and tourists created while generating. Removing
inside `onOffered` is impossible: the contract is added to the list after the event. Filtering at body selection
(`GetNextUnreached`) was not done: the contract-level rule covers every type and other mods.

## 2026-11-29 — Contract bodies are read from fields only; the Sentinel inner body is ignored
The reader sweeps fields (CelestialBody, collections, progress milestones) of the contract and its parameters, plus the
part test parameter's body name; never properties. `SentinelContract.innerBody` is skipped.
**Why:** third-party getters may do work or throw. The inner body only bounds an orbit and is usually not mentioned, so
it would remove offers for nothing; if the text names it, the name scan still does. The description getter reseeds
Unity's global random generator, so the state is saved and restored around it.

## 2026-11-29 — In the name scan, longer names claim their text first
Replaces "known names are masked first": all names compete, longest first, a known name winning a tie.
**Why:** masking every known name first would never find a hidden "Gael II" next to a known "Gael".

## 2026-11-29 — Contract Configurator's own offer list is filtered too
Contract Configurator keeps its offers in `ContractPreLoader`, not in `ContractSystem.Contracts`, and replaces Mission
Control with one that shows them. The sweep reads that list by reflection (no dependency) and withdraws the same way;
the self-test and the DevWindow log see it too. If the list is not found, one warning is logged and only the game's
offers are filtered. This corrects the spec's assumption that the "offer appears" trigger would catch them.
**Why:** with the mod installed, offers named hidden bodies (seen in game with Anomaly Surveyor).
**Known cost:** it keeps generating contracts about hidden bodies, which are withdrawn again (about two a second in a
career with everything reached). Refusing inside its generator would stop that; not done yet.

## 2026-11-29 — The KSC Observatory building returns to v0.1
The clickable building is a v0.1 item in parallel with the slices, like the contract filter (`docs/specs/v0.1-ksc-building.md`),
and the spec owns buying levels (the rule, its entry points, the level list). Art may stay placeholder. This replaces "the KSC
building moves to v0.3" in "Observatory levels are Skywatch's own; the KSC building moves to v0.3" (2026-11-28); that entry
is left as written.
**Why:** how the Observatory is reached, how levels are bought and saved, and how a level names its model must not change
after release; adding the building in v0.3 would have changed all three for players who already have saves. Models can be
swapped later without changing that structure.

## 2026-11-29 — Stock UX on top, Skywatch architecture underneath
Where ResearchBodies or stock gave players a good experience, Skywatch keeps the experience and builds it its own way: rules
in Core, a thin layer, Harmony patches where stock UI must read Skywatch's data. Patches follow the existing rules (never a
one-line wrapper, low priority, fail-open, listed in the `Patched` lines). A patch that would replace a large stock method is
reported in the plan and decided by Alex first.
**Why:** Skywatch is a successor; players should find what they knew where they knew it. ResearchBodies reached its UX by
letting stock own its data (levels in stock facilities, texts pretending to be the Tracking Station), which made it fragile
and kept rules out of reach of tests. Replacing large stock methods is the kind of patch that breaks with other mods.

## 2026-11-29 — The building is a shell; the toolbar is its fallback in the Space Center
The building opens the window, shows the level and sells the next one through the stock facility menu; it holds no rule and is
never required. Any failure to create it logs a warning and the Space Center shows the toolbar button instead. The Tracking
Station always has the button (no building there). `toolbarButton = always` forces the button in the Space Center. The
building is indestructible in v0.1. The stock building picker gets the Observatory at the end of its list only if research
finds that safe.
**Why:** ResearchBodies' building was the single door to its Observatory, so its ~1000 fragile lines could lock players out.
Skywatch can detect a failed creation but not a building that exists and cannot be reached (covered, buried by a pack's
terrain), hence the setting. Destruction needs collapse objects, wrecks and art, and can be added later as a new rule ("a
destroyed Observatory starts nothing") without changing access or upgrades. ResearchBodies rebuilt the picker's whole array in
scene order; appending one entry is only worth it if the picker allows it.

## 2026-11-29 — Levels are bought through the stock menu and the window, with the rule in Core, in Career and Science mode
One purchase rule in Core (only the next level, price per level and mode, a reason when it cannot be bought, effect immediate,
allowed during an activity, never down), reached from the building's stock facility menu (patched to read Core) and from the
Observatory window. Career pays funds, Science mode pays science, with a patched upgrade button in the stock menu there.
Charges use the stock upgrade transaction reason and price modifiers. Buying always asks for confirmation. If a menu patch is
missing, the menu has no upgrade button and the window still sells; a stock purchase that bypasses Core never happens.
**Why:** the stock menu is where players upgrade buildings, and ResearchBodies used it; routing it to Core keeps one rule for
both modes and both entry points. ResearchBodies had no purchase in Science mode; in Skywatch levels decide what can be
discovered (reach, sectors), so a fixed level would either skip the progression or block it. Spending science competes with
the tech tree like funds do in Career, and never leaves a dead end (a pack's home moon beyond level 1 waits for a purchase,
not for a discovery that cannot happen). Gating levels by discoveries was considered and rejected for those reasons.

## 2026-11-29 — Skywatch keeps the level; the stock facility mirrors it; levels are a list
The level stays in Skywatch's scenario. A stock facility, if kept, is set to it on load and after every change and only picks
the model and feeds the menu; it is kept out of stock's facility save if possible, otherwise its saved value is ignored
(Skywatch wins, logged). Stock cheats that set all facilities do not change the Observatory. Its facility id is Skywatch's own,
never ResearchBodies' `SpaceCenter/Observatory`. Levels are `LEVEL` nodes in `Settings.cfg`, three by default with reaches
1 / 4 / 8 (before: 1 / 5 / 9); level 4 is left for planet packs (v0.8). A saved level above the list works as the highest
and is not lowered.
**Why:** two saved levels drift, and the one Core reads must be the truth. The list shape makes a fourth level one more node.
The old keys (`level1Reach` …) had not been released, so they are replaced without migration. The reaches were set in the
slice 3 design conversation.

## 2026-11-29 — The Observatory stands near the Tracking Station, anchored to the KSC, with a model per level
Placed relative to the KSC's own object (never by body name), at the terrain height, at an offset chosen in game with a Debug
placement tool and adjustable in settings; never overlapping a stock building at any of its levels. Each `LEVEL` names its
model; v0.1 ships the stock R&D dome cloned at runtime at 0.8 / 1 / 1.2 scale, falling back to a primitive and then to no
building. Visible in every scene that shows the KSC, clickable only in the Space Center. Sandbox and Other show the highest
level. ResearchBodies' coordinates are not used (All Rights Reserved file).
**Why:** ResearchBodies players know the spot; anchoring to the KSC follows packs that move it; a model reference in the level
list lets final art arrive without code. A building that vanishes when flying over the KSC would look like a bug. Stock
Sandbox shows facilities fully built.

## 2026-11-29 — ResearchBodies installed disables Skywatch
If ResearchBodies' assembly is loaded, Skywatch installs no patch and runs nothing for the session, leaves its save data
untouched, and shows once in the main menu: "Skywatch is a successor to ResearchBodies: both hide celestial bodies and run a
KSC Observatory, and they cannot work together. Skywatch stays off while ResearchBodies is installed. Nothing in your saves is
changed." Importing ResearchBodies saves is left to the replacement milestone (v0.3).
**Why:** both mods hide bodies, filter contracts and patch the Tracking Station with discovery states of their own; together
the save would be unpredictable. The check is per installation, not per save, because ResearchBodies' patches are global
even where it is disabled for a save. "Successor" explains the conflict without blaming either mod.

## 2026-11-29 — Sky sectors are seen from the home world; systems stay together; the home system is only surroundings
A body's sector is the ecliptic longitude of its system body (the ancestor whose parent is a star) seen from the home world's
centre, for every instrument; magnitudes still come from each instrument's position. Longitude grows with the home planet's
motion from a zero fixed in space (the game's inertial reference axis projected on the ecliptic, with a fallback). The home
system is never in a sector. Membership is evaluated at the activity's end time. Spec: `docs/specs/v0.1-sky-sectors.md`.
**Why:** a sky seen from home is the real sky and teaches real patterns (inner planets stay near the star, outer planets are
closest opposite it); a moon in its planet's sector tells the player exactly where to look for it; one region per body keeps
surveys from overlapping. A sector meaning the same for every instrument keeps the strip valid when v0.2 telescopes arrive.

## 2026-11-29 — Moons are still found only after their planet is Surveyed, and the player is told when one is waiting
The slice 1 rule stands (a moon is a candidate only once its parent is visible Surveyed). A body visible Surveyed or above
whose Unknown moons are within reach now or at its next closest approach shows "faint companions" (catalog, details, strip
halo); the Observe report stores a line about its surroundings. Never a count, name or position of the moon. This brings the
parking-lot item "Hint of undiscovered moons on a Surveyed planet" into v0.1.
**Why:** every moon of another planet was found after its planet, by looking at it; requiring Surveyed rather than Resolved
is a game choice that keeps one step at a time, like Observe and Study of moons. Without a visible sign the second survey
would depend on reading the guide. "Faint companions" is an astronomer's phrase and says something follows the planet
without saying what.

## 2026-11-29 — The Observatory window shows the sky as a strip of real positions, with an eyepiece view
The Sky section has a home cell (the surroundings) and 8 sector cells with the star and every known body outside the home
system drawn at its current longitude, in its map orbit colour, hollow when Resolved and filled above, known moons as small
marks, a halo for faint companions and a dashed line opposite the star. A selected planet shows an eyepiece view: its known
moons left and right at their apparent offset. A top-down system view is left for v0.6.
**Why:** choosing a sector needs to know where things are; drawing them where they are teaches oppositions without a word.
The orbit colour links the strip to the map; state in the shape keeps colour from being the only cue. The eyepiece is what an
observatory sees (Galileo's notes of Jupiter) and costs one dimension. A top-down view duplicates the Tracking Station, which
the window opens over, and would need a log scale and line drawing that v0.6 rewrites anyway.

## 2026-11-29 — The Observatory window gets its own dark skin
A skin built in code: rounded corners, a black 1 px border, a near-black window background at about 92% opacity, everything
else opaque. Still IMGUI until v0.6. The DevWindow keeps the game's skin. This adjusts "IMGUI for the Observatory window until
the full-screen UI" (2026-11-27), which said "with the game's skin"; that entry is left as written.
**Why:** the strip relies on colour, which reads well on dark and washes out on the light grey skin; stock's modern screens
are dark. Only the background is translucent so text stays readable.

## 2026-11-29 — Each region remembers its last survey
The surroundings and each sector keep the last survey's time, reach, confirmed names, "nothing new", traces and more-detected
flags, and a survey count; shown as one line and a "~" mark. No rule reads it; no backfill.
**Why:** paid attempts make memory valuable ("nothing new at reach 4" stops meaning anything after level 3); the age of the
line lets the player judge, since planets move between sectors. One entry per region is enough; the full text stays in the
Observation log.

## 2026-11-29 — Sector surveys cost and last the same as surroundings surveys; the KSC surveys only the home surroundings
A sector survey uses the level's survey cost and the survey base duration. The surroundings of other planetary systems are
surveyed only by instruments inside their sphere of influence (v0.2); from the KSC their moons are found through the sector
survey.
**Why:** a sector is a direction, not a distance; the cost of seeing farther is the reach, already priced by level. Time is
free, so a longer duration would cost nothing. Surveying a system from inside it (all its moons, from close) is what gives
v0.2 telescopes their purpose.

## 2026-11-29 — Other stars follow the body rules; interstellar discovery is v0.6
In v0.1 another star is found as a star in a sector survey and its planets follow the usual rules (usually beyond reach).
Finding planets of other stars, star luminosity and binaries are left to v0.6, with star diversity.
**Why:** multi-star packs must not break, but interstellar discovery is a deep-sky loop of its own.

## 2026-11-29 — Balancing measures experiences by simulating players, in stock; packs are tuned by patches
A development scenario (`autotest.sh balance`) samples real orbits for 10 home years and simulates a blind and an informed
player with Core's rules. Stock targets: no wasted upgrade, informed play needs at most half the surveys, blind play finds the
always-visible bodies within two passes of the sky, timing matters at every level, Eeloo/Bop/Pol stay beyond the KSC, each
level announces the next, level prices below the Tracking Station's (Career) and at most half the science they open (Science
mode). A failed target changes numbers, approved by Alex, never the target. Planet packs get the report only; v0.8 ships
ModuleManager patches with tuned levels for popular packs.
**Why:** the fraction of days a body is within reach measures a player who picks dates at random, and time is free; what
costs is paying for a survey at the wrong time, and the principle to test is that informed play spends less. Stock is the
baseline every pack starts from; numbers are what ModuleManager exists to change.

## 2026-11-30 — The Observatory building has no stock upgradeable facility
It is a `SpaceCenterBuilding` subclass with its own model: no `UpgradeableFacility`, so nothing is mirrored, saved by the
game or touched by cheats. This settles "Skywatch keeps the level; the stock facility mirrors it" (2026-11-29): there is no
facility to mirror. The stock menu is fed by two postfixes (`KSCFacilityContextMenu.OnFacilityValuesModified` and
`PreviewNextLevel`); its buttons are answered by an override, so the stock upgrade code is never reached. The setup stock
needs a facility entry in `PSystemSetup`: it is added just before and removed as soon as the building is set up, because a
new Career walks that list assuming every entry is an upgradeable facility.
**Why:** a facility would be a second copy of the level to keep right, and ResearchBodies' route (a cloned R&D facility in
the permanent list) is the fragile one. **Known cost:** if a menu patch fails the menu shows level 1 with a disabled button
(the window still sells), and mods that act on stock facility upgrades do not see the Observatory's.

## 2026-11-30 — The stock menu opens with the right button
As for every stock building: left click opens the window, right click the facility menu, hover highlights. The spec said
hover would show the menu.

## 2026-11-30 — Upgrade prices follow stock in Career only
In Career the difficulty's funds penalty multiplier and the currency query (strategies) apply; the game is charged the amount
before strategies, since it applies them itself. In Science mode the science price is not multiplied by the funds penalty:
stock prices no building in science. The game is saved after a purchase, as stock does after an upgrade.


## 2026-11-30 — Sky vectors are converted to the game's inertial frame
The layer converts difference vectors with `Planetarium.Zup.LocalToWorld(delta.xzy)`; the ecliptic normal is the home
planet's `OrbitFrame.Z` and the zero is the +x axis the longitudes of the ascending node are measured from.
**Why:** the game's world axes turn with the home world and are frozen at a different angle in each scene and session,
so sectors computed in them would move between scenes and saves.

## 2026-11-30 — Balancing: measured values, adopted numbers (provisional)
`autotest.sh balance`, stock, 10 home years, 100 start dates per strategy and level. In-space-high science values:
Moho 7, Eve 5, Gilly 6, Duna 5, Ike 5, Dres 6, Jool 6, Laythe/Vall/Tylo/Bop/Pol 8, Eeloo 10 (home moons: 2 and 2.5).
Tracking Station: 150,000 (level 2) and 563,000 funds (level 3). Best magnitudes: Eve −3.65, Moho −1.24, Duna 0.67,
Jool 1.55, Ike 2.62, Gilly 4.99, Dres 6.44, Tylo 6.55, Laythe 6.94, Vall 8.05, Eeloo 8.91, Bop 11.37, Pol 12.21.

With reaches 1 / 4 / 8 and science prices 100 / 400, E2 failed at both levels and H at level 3. Adopted: reaches
**1 / 4.5 / 8.8** and science prices **100 / 250**; every target passes (E2: informed 12.7 against 48.2 surveys at level
2, 14.4 against 42.8 at level 3; E3: 98% at both). Funds prices unchanged. **These numbers are provisional:** Alex
wants rounder ones, to be revisited (shifting `theta0Arcseconds` moves every magnitude by a constant). E5 holds with
little margin (Eeloo 8.91 against 8.8). The window shows a reach with one decimal when it has one.

Two readings of the spec were fixed in the measurement, without changing targets: a level "opens" a body only if it can
search for it (outside the home system that needs sectors), and the informed player also follows the faint companions
of bodies already known when it starts. "Found nothing" (the informed player's skip rule) means no discovery and no
hint.

## 2026-11-30 — Sky choices not fixed by the spec
- Strip colours are the full-brightness colour of a body's map icon (`OrbitRendererData`, read by reflection), not the
  half-bright orbit line, and dark colours are lightened: they have to read on the dark window.
- A button that cannot be used has its own opaque grey style instead of the game's translucent disabled look.
- The Observe report's "Around it" line uses the reach the observation started with and the positions at its end, like
  surveys.

## 2026-11-30 — Observatory window layout: compact header, sky band, two columns
One-line header (level, reach, speed, capacity, upgrade on the right). The sky strip is one continuous night-sky
band (fixed starfield, ecliptic line, longitude ticks, 8 sectors with thin dividers), with the star drawn at its
exact longitude and a thin dashed opposition line at exactly 180° from it, labeled at the top; the legend sentence
goes to "How it works". One summary line for the selected sector with its Survey button. Catalog and details side
by side; the log below takes the remaining height and is the only scrolling area besides a long catalog. The eyepiece
stays, compact (about 60 px), in the details column beside the text lines. States
are colored (Resolved amber, Surveyed blue, Characterized green) and always keep their word.
**Why:** the first layout spent most of its height on empty sector cards, a full-width eyepiece box and stacked
sections, with a scroll nested inside another. Exact positions for the star and opposition let the player read
the sky (outer planets near the line are closest) and show it moving over days. The starfield is decoration only:
fixed, dimmer and smaller than any body marker, so it never hints at a hidden body.

## 2026-11-30 — Observatory window drawing choices
- The window is placed with explicit rectangles (`GUI.Window`, no `GUILayout`): no outer scroll, sizes known on every
  event, no layout options allocated per frame.
- The sky background (gradient, starfield, ecliptic, dividers) is one texture generated per size in screen pixels; only
  the selection, tints, opposition line and marks are drawn over it.
- Sections are separated by thin lines with space around them; the columns have no boxes and the tabs are underlined
  names. The home world's chip is as tall as the sky band.
- Buttons carry the short price ("Observe · 1,000 · 6 d"), with the full sentence as tooltip; on the summary line the
  short price or the reason sits beside the button. Catalog and magnitude lines use short forms ("mag 0", "Y1 D104").
  Report texts are unchanged.
- Colliding names take the first free row of two (below and above the ecliptic), the selected sector first; this
  replaces "only the selected sector's colliding names are drawn".

## 2026-11-30 — The surroundings are surveyed from the home planet; the band follows time warp
- **Survey the surroundings** is only in the details of the home planet, the one body with surroundings seen from the
  KSC; the summary line keeps the button for sectors only. The home chip, and opening the window, select that planet.
- The band's positions are refreshed up to five times a second once an hour of game time has passed. Only positions:
  faint companions, hints and colours keep the daily refresh.
- A level without sectors shows the band greyed and faded. Log entries are separated by a blank line.
**Why:** one place per action; at high warp a refresh every few seconds made bodies jump across the band.

## 2026-11-30 — "Survey its sector" answers the faint companions
In the body details the button is offered only for a body marked with faint companions, right under that line. Any sector
can still be surveyed from the sky band.
**Why:** beside the band's own survey button it read as a duplicate; next to the hint it says what to do about it.

## 2026-11-30 — Companions in the details: three sentences, and surveys only when there is something to find
Under a body: "Faint companions: …" with the survey button; "Faint traces near it: something may be there, but seeing it
will need a better instrument." without one; or "No companions seen." **Survey the surroundings** is offered only when
some body of the home system has companions. The traces sign already existed in Core and in the Observe report; the
window now shows it.
**Why:** without companions a survey can confirm no moon of that body, so the button only sold "nothing new". The traces
line tells the player a better instrument is worth it without naming or counting anything. "No companions seen with this
instrument" read as a promise that an upgrade would show some.

## 2026-11-30 — No home chip: the home planet's details have the surroundings view
The sky band takes the whole width and is about sectors only; no sector is selected on opening. The home planet's details
are like any planet's: companions, the box with its moons, survey and the history of the surroundings. Seen from on it,
the moons are drawn from above, each in its real direction on a ring in order of distance (the radius means nothing else).
In a planet pack whose home world is a moon, the home planet is seen from outside, as other planets. In the box, names sit
next to their moons in the moon's colour, and the outermost moon uses 85% of the width instead of 45%. Seen from outside, the box is schematic (distances are the
map's business): each moon has its own orbit, drawn as a ring seen at an angle in a darker shade of the moon's colour, in orbit order; one or two moons keep the
side they are on; three or more are spread all around, each a golden angle past the one inside it, so every name has
room, and the side is then not shown. The box is 170 high for it, shrinking to 130 when the details under it need the room. Spread without orbit lines, many moons read as scattered dots. A body without
companions says "No more companions seen." when some of its moons are known, "No companions seen." otherwise.
This replaces the home cell and chip of the entries above.
**Why:** the chip was a second way into what the catalog already had. At 45% several moons piled up on their planet, and
names in rows were hard to match with their dots. "No more" tells a planet with found moons from one without any seen,
using only what the player knows.

## 2026-11-30 — The window stays under the game's top bar
Its height and position leave the bar with funds, reputation and science free; the Observation log takes the loss.

## 2026-11-30 — v0.1 lets level 3 discover every stock body (provisional reaches 1 / 6 / 12.8)
v0.1 is the first public release and must match ResearchBodies, where everything could be found. The level 3 reach goes
from 8.8 to **12.8**: measured over 10 home years, Eeloo and Bop are then always within reach and Pol, the faintest
(12.21 to 13.51), 35% of the time, never out of reach for more than 361 days (one home year is 426). Level 2 goes from 4.5
to **6** so the steps stay even: it opens Moho, Eve, Duna and Jool always, Ike 64% and Gilly 12% of the time, and Dres,
Tylo and Laythe fall within the faint-signal window, announcing level 3. Target E5 of the slice 3 spec ("Eeloo, Bop and
Pol never within reach") is replaced for v0.1 by "every stock body within reach at level 3 at least once per home year".
Prices unchanged; the balancing run is repeated with the new numbers. Adjusts "Balancing: measured values, adopted numbers
(provisional)" (2026-11-30), which is left as written.
**Why:** parity with ResearchBodies matters more for the first release than keeping work for telescopes that do not exist
yet. 12.8 keeps timing meaningful at level 3 (Pol near Jool's best, about 50% chance at the limit) where 13.5 would make
everything permanent and 12.5 would leave Pol out of reach for up to five years. A magnitude-13 limit is a modest real
ground telescope. v0.2 decides whether level 3 goes back below Eeloo, Bop and Pol (saved states never go down, but players
would need telescopes for what they had not found) or keeps its reach and gives telescopes other roles.

## 2026-11-30 — Window palette: muted dark blue-green
Only the base colours change: dark slate-teal surfaces and lines, off-white text and a soft cyan for selection and
activity, low in saturation, in the manner of editor themes such as Dracula. The coded colours stay: bodies (from the
game), discovery states and warnings. The window's corners are rounder (14) than those inside it (6).
**Why:** the neutral greys read as flat.

## 2026-11-30 — Window fonts: Saira, Michroma and Nunito, shipped in an AssetBundle
Saira for ordinary text (bold for the level and the sector), Michroma for the title, "Sky seen from" and the body name,
Nunito for small dim text. Unity loads fonts only from an AssetBundle here: `tools/build-fonts.sh` builds
`GameData/Skywatch/Fonts/skywatch-fonts` (versioned) from `tools/fonts` with Unity 2019.4.18f1. All three are under the
SIL Open Font License, with no reserved names; their licences ship beside the bundle. The Saira and Nunito files are
fixed weights taken from the variable fonts, and Saira's line height is brought from 1.57 to 1.25 em to fit the rows. Without the bundle the window keeps the game's font.
**Why:** a look of its own that stays legible. The bundle is built for Windows; Linux and macOS are not verified.

## 2026-11-30 — Moon marks in rows; the sector line is the band's footer
Moon marks on the band go under their planet in rows of two or three (one alone only when there is only one), up to six
before "+N"; the band is 10 px taller for the second row and the planet's name goes under the moons. The band's title
stands a little off it, and the selected sector's line sits close under it.
**Why:** a single row ran into the neighbouring marks, and the sector line read as a section of its own.

## 2026-11-30 — Darker title and footer bars
The window's title and Close bars are darker than its body and nearly opaque; the body is a little more transparent than
before (alpha 224 against 247 for the bars). Both are part of the window's texture.
**Why:** the bars frame the content while the scene shows through a bit more.

## 2026-11-30 — The details column scrolls when it has to
The body details get a scrollbar only when they do not fit their column, after the eyepiece has shrunk as far as it does;
choosing another body returns them to the top.
**Why:** at 140% UI scale a body with faint companions and a full profile left its action button out of reach.

## 2026-12-01 — Magnitudes have two decimals, in the rules and on screen
A body's apparent magnitude is rounded to two decimals as soon as it is computed, and every text shows both. Reaches keep
their short form (one decimal only when they have one).
**Why:** whole numbers hid how far a body was from the reach. Rounding before the rules use it means a body never reads
as within reach while the rules say otherwise.

## 2026-12-01 — The R&D archive hides Unknown bodies, fails open, and shows a neutral icon at Resolved
The archive lists a body when it is visible Resolved or above, and shows a subject only when its body is listed; the rule
is in Core and the stock screen is filtered by patches that fail open. Subjects of hidden bodies (old saves, other mods,
bodies lowered with the DevWindow) are never changed or removed: they appear once the body is Resolved. Stock science in
a save does not reveal its body. At Resolved the row's icon is neutral; the stock icon appears from Surveyed. No setting.
Spec: `docs/specs/v0.1-archive-visibility.md`.
**Why:** "hidden" here is Unknown, not below Characterized as for contracts: the archive only names a place, and the name
is known from Resolved, when the observing campaign starts. The stock icon is a picture of the body, which Resolved has
not seen. Revealing bodies from old science would be a new discovery rule; it belongs with importing ResearchBodies saves
(v0.3). Failing open keeps the R&D usable when a patch breaks; a leaked name costs less than a broken screen.

## 2026-12-01 — The archive is filtered after the game builds it, with two narrow patches
A postfix on `RDArchivesController.AddPlanets` removes rows and sets the neutral icon; a `void` prefix on
`CacheReportLists` swaps the screen's own copy of the subject list for a filtered one, from which filters, counts, totals
and the instructor all follow. No stock method is replaced and no R&D data, subject or prefab is changed. A change while
the R&D is open shows the next time it is opened: the game is paused there and stock has no safe rebuild.
- **The body of a subject** is what stock reads from the id; for ids it cannot read (vessel recovery), the bodies stock's
  `ScienceSubject.IsFromBody` accepts are compared and the longest name in the id wins (that test is a substring one).
- **Neutral icon:** stock has no generic body icon (a row's picture is the body's own model), so a grey disc made in code
  stands in, a placeholder like the building's.
- **The body of a row** is the one whose game object has the row's name: rows come from the system prefab, which keeps
  the name a body had before a planet pack renamed it.
- **Rows under a removed row** go with it, as stock destroys them with their parent.
- **Known limit:** a body a planet pack lists without an icon shows the disc while only Resolved.
**Why:** recovery results are the likeliest old data about a hidden body, and stock's own reading misses them. A prefix
that replaced the list building would have to follow every game and planet pack change of a large method.

## 2026-12-01 — The top level's reach is read from the loaded system
`reach = auto`, the default of level 3: the faintest body's magnitude at its closest plus 0.5, rounded up to a whole
number. Distances come from the orbits' semi-major axes, so it does not depend on the date; it is computed each time the
game starts and never saved (a running activity keeps the reach it started with). Stars, the home world and bodies with
an inactive scaled body (a pack's barycenters) do not count, and the level is never below the one before. One rule for
stock and planet packs: stock gives **13** (was 12.8). Levels 1 and 2 stay 1 and 6.
Accepted trade-off for v0.1: in a pack with very faint bodies level 3 is strong, since everything brighter gets the
highest survey chance and the shortest observations. Orbital telescopes (v0.2) can take that role back. Replaces the
level 3 number of "v0.1 lets level 3 discover every stock body" and the fourth level planned for packs.
**Why:** with a fixed 12.8, 10 of the 32 bodies of the test planet pack (best magnitudes 13.65 to 21.45) could never be
discovered. The mod must not name bodies or ship per-pack numbers.

## 2026-12-01 — What v0.1 still needs before publishing
`docs/specs/v0.1-release-readiness.md`, plus the Observatory's final art and placement. In v0.1: every text translated
(`en-us`, `es-es`, `es-mx`, `fr-fr`, `ja`, `ru`, `zh-cn`, `pt-br`), a few structural options per save (moved from v0.3),
KSPedia pages, the release package and a short closed beta. Translations other than `en-us` say how they were made and
ask native speakers to review them.
**Why:** it is the first public release and a successor to ResearchBodies, which ships those languages; the KSPedia is
where a player is expected to learn how discovery works.
