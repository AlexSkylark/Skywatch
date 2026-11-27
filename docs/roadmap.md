# Main Concepts

- Initially centered on “Observatory” facility of KSC (change name later)
- Later expanded to ground bases and vessel parts to build space telescopes from
- **Sky Survey (Wide-Field Scanning) -** Survey an angular slice of the sky for anomalous readings. Can discover both celestial bodies or Deep Sky Anomalies.
- From there, objects discovered by the survey cover the 2 main feature paths:
    - *Celestial Body Discovery* (ResearchBodies legacy)
        - celestial bodies go through these stages of discovery:
            - **Unknown** → hidden from player entirely (before being picked up by wide scan)
            - **Resolved** → name revealed, orbit (only orbit) shown in tracking station
            - **Surveyed** → body appears on tracking station. Observation profile: classification code (type, size relative to the home world, atmosphere/ocean) + prominent biome (see `docs/specs/v0.1-body-profile.md`). At this point, telescopes can be commited to it to gather science, (single experiment without multipliers - if done on a planet, increases chances of wide-field scan detecting its moons)
            - **Characterized** → body appears on flight mode, meaning player can send vessels there, science multipliers switch on, etc
        - farther planets (beyond Duna) need extra infrastructure (space telescopes, ground observatories)
    - *Deep Sky Observation*
        - core loop involves charting and observing “regions” (angled slices) of the sky from Kerbin, and identifying/analyzing anomalous readings, following this sequence:
            - **Focused Observation (Narrow-Field Study):** Commit telescope(s) to classify the reading and figure out what the anomaly actually is.
            - **Object Characterization (Spectral Analysis/High Resolution Study):** Commit telescopes/observation tools to the identified object and gain gradual science points from different data collecting experiments.
        - farther/more exotic objects need more specialized parts/upgrades.

# Priorities

1. **Replace ResearchBodies first.** It is abandoned and nothing else fills the gap: hidden bodies, progressive discovery, a KSC Observatory, discovery telescopes, discovery contracts.
2. **Then build what no other mod does** — the Deep Sky loop.
3. **Interop last.** CactEye, SCANsat, planet packs etc. come after the core loops are solid.

Rule of thumb: don't build features CactEye or SCANsat already cover; plug into them later instead.

# Design constraints (apply from v0.01)

- **Telescope is an abstraction, not a part.** Observation capability (aperture/range/observation types) lives in a module/interface so any part — Skywatch's own, CactEye's, ground bases — can provide it later via ModuleManager patch.
- **Discovery state is per body and planet-pack aware.** No hardcoded stock bodies (Kopernicus/planet packs must work).
- **Asteroids & comets are out of scope** for the core loops. Stock + CactEye already handle asteroid discovery; Skywatch must not touch the stock spawn system.

# Visibility rules (decided for v0.01)

What each discovery state shows the player:

| State | Tracking Station | Map View | Targetable |
|---|---|---|---|
| **Unknown** | nothing | nothing | no |
| **Resolved** | orbit line + name only (no body) | orbit line + name only | no |
| **Surveyed** | body visible, biome info | orbit + body | no |
| **Characterized** | full | full | yes |

- **Moons follow their parent** (a moon is never discovered before its planet — the planet is far brighter, and a moon's orbit is defined relative to it):
    - *Visibility is capped by the parent:* each body keeps its own saved state, but what the player sees is `min(own state, parent's visible state)`, recursively. When the parent advances, the moon appears at the state it already had.
    - *Revealing propagates upward:* anything that reveals a moon (a vessel there, a debug tool) raises its parent to at least the same state.
    - Normal discovery logic should already prevent finding moons of unknown planets; these rules are the safety net for old saves, planet packs and debug tools. Both are game rules → Skywatch.Core, with tests.
- **Vessels at a body that is not Characterized** (old save, debug tool, other mods): the body is automatically revealed as Characterized (propagating up to its parent), with the reason logged. A save must never break.
- **Game modes:** Career and Science hide bodies. Sandbox starts with everything Characterized; an option to hide bodies in Sandbox too comes with the difficulty settings (v0.3).
- **Initial states** (Career and Science): the root star, the home world and only the home world's *most prominent* moon start Characterized. Prominence is the apparent diameter seen from the home world (radius ÷ semi-major axis); on a tie, the moon that comes first in the body hierarchy wins, so the choice is deterministic. Every other moon of the home world starts **Unknown**, not Resolved (Resolved would already show its name and orbit and spoil the discovery). The rule is structural, so planet packs need no hardcoded names; in stock it means Mun is known and Minmus is not.
    - *Why:* it gives the level-1 Observatory an immediate target close to home, and that first discovery works as the tutorial of the whole discovery loop, before any interplanetary trip.
- **No grey "blob" placeholders** for Resolved bodies in Phase 1: Resolved shows orbit + name only.

# Rough roadmap

## Phase 1 — ResearchBodies parity

- **v0.01 - First Light:** Foundational work. Per-body discovery state + save persistence, hiding bodies according to state (tracking station, map view, flight), early Observatory UI (floating window).

*Early Alpha Phase - features are built iteratively, lots of bug fixing and feedback collection*

- **v0.1 - Galileo:** core loop for Celestial Body Discovery from the KSC Observatory (wide-field survey → Unknown/Resolved/Surveyed/Characterized). Observatory upgrade levels with *meaningful* effects (range, survey speed) — not just contract gating.
    - *Design requirement:* discovering the hidden home moon (see "Initial states") must be cheap and quick with the level-1 Observatory — close to guaranteed on the first survey. In stock that moon is Minmus, the classic early-career science farm; early progression must never stall on it.
    - Stock contracts that name hidden bodies (exploration, world firsts) must be filtered. Since a home moon is hidden from the first day of a new game, this applies from the start of the game, not only to far-away bodies.
- **v0.2 - Hubble:** discovery telescope parts (orbital), needed for bodies beyond Duna. Range/capability scaling, tech tree placement.
- **v0.3 - Pioneer:** contracts & career progression for discovery, difficulty settings. Contracts should be worth doing (a known weak spot of ResearchBodies).

**Milestone: ResearchBodies replacement.** A player can drop ResearchBodies for Skywatch and keep the same core experience.

## Phase 2 — Deep Sky (what no other mod does)

- **v0.4 - Kepler:** core loop for Deep Sky Observation (sky regions, anomalies, Focused Observation, Object Characterization).
- **v0.5 - VLA:** ground observatory capability (base parts, Kerbal Konstructs interop).

*Solid Alpha phase - move from core building to work on public feedback and enrichment of existing features*

- **v0.6 - Gaia:** deepen deep sky loop - more observable entities, star diversity, new observatory UI (full screen), sky map.

## Phase 3 — Interop & expansion

- **v0.7 - Magellan:** expand *celestial body* loop into “intel”. Synergy with SCANsat.
- **v0.8 - Interop:** CactEye, planet packs, other mods (see Mod Interop below).
- **v0.9+:** polish.

# Mod Interop (deferred — v0.8)

## CactEye 2 (Refocused)

**What CactEye covers:** modular orbital telescope parts, processor-based science on *already-known* bodies (Wide Field, Asteroid, Occultation cameras), and asteroid discovery via a reduced stock spawn chance. No discovery/hiding progression, no deep sky.

**Principle:** Skywatch = discovery & progression layer; CactEye (when installed) = one of the hardware providers.

**To handle when we get here:**
- Register CactEye optics/processors as Skywatch telescopes (MM patch — cheap if the telescope abstraction constraint was followed).
- Block or reduce CactEye science on bodies below **Surveyed**, so it can't bypass discovery.
- Avoid double science for the same observation (stack, shared cap, or replace).
- Keep CactEye optional, detected at runtime.

## SCANsat

- Synergy planned in v0.7 (intel). Don't duplicate orbital surface mapping.

# Ideas parking lot

- Comets/asteroids as Sky Survey anomalies (would need careful integration with stock spawning and CactEye).
- Progressive visual reveal of bodies (ResearchBodies showed undiscovered bodies as grey blobs) — decided: not in Phase 1 (see Visibility rules). Revisit later as polish.
- Hint of undiscovered moons on a Surveyed planet (e.g. "possible satellites detected") as a nudge toward observing it.
