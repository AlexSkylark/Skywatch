# Main Concepts

- Initially centered on “Observatory” facility of KSC (change name later)
- Later expanded to ground bases and vessel parts to build space telescopes from
- **Sky Survey (Wide-Field Scanning) -** Survey an angular slice of the sky for anomalous readings. Can discover both celestial bodies or Deep Sky Anomalies.
- From there, objects discovered by the survey cover the 2 main feature paths:
    - *Celestial Body Discovery* (ResearchBodies legacy)
        - celestial bodies go through these stages of discovery:
            - **Unknown** → hidden from player entirely (before being picked up by wide scan)
            - **Resolved** → name revealed, orbit (only orbit) shown in tracking station
            - **Surveyed** → body appears on tracking station. Observation profile: classification code (type, size relative to the home world, atmosphere/ocean) + prominent biome (see `docs/specs/v0.1-body-profile.md`). At this point, telescopes can be committed to a **Study** of it: its science (not repeatable) completes the body's observing campaign in the game's science archive and also characterizes it. A Characterized planet makes its moons easier to detect.
            - **Characterized** → body appears on flight mode, meaning player can send vessels there, science multipliers switch on, etc. Reached by a Study, or by a vessel entering the body's sphere of influence
        - faint bodies (small, far from the observer or far from their star) need extra infrastructure (space telescopes, telescopes sent to other planets, ground observatories). See "Discovery loop".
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

# Discovery loop (decided for v0.1)

**Principle: realistic underneath, simple on top.** Physics decides what is possible; the player sees actions,
costs, durations, one-sentence reasons and a short report after every activity. One pair of numbers is shown:
the **magnitude** of a known body (now, and at its next closest approach) against the **reach** of the instrument.

- **One attribute.** A body's apparent magnitude comes from its size, its distance to the observer and its
  distance to the star that lights it, at that moment. Higher magnitude = fainter, as in astronomy. Each
  instrument *reaches* a magnitude; the reach is a hard maximum for every action. Stars are always visible.
  Not modelled in v0.1: albedo, phase, star luminosity.
- **Three activities, one per stage:**

| Step | Activity | Possible when | Effect of the margin (reach − magnitude) |
|---|---|---|---|
| Unknown → Resolved | **Survey** the surroundings or a sky sector | parent visible Surveyed or above; body in the surveyed region; within reach | chance: 50% at the limit, 95% from 2 below; +1.5 for a moon of a Characterized planet |
| Resolved → Surveyed | **Observe** the body | within reach at the start; parent visible Surveyed or above | duration: longer near the limit |
| Surveyed → Characterized | **Study** the body (science) | within reach at the start; parent visible Characterized | duration: longer near the limit; grows with the body's own orbital period |

- **Fiction:** Resolved means "orbit determined", not "first seen". Bright planets were wandering lights the
  kerbals always saw; the Observatory is what turns them into places.
- **Surveys:** each eligible body rolls on its own (seeded when the activity starts, evaluated at its end). An
  instrument confirms at most its **confirmation capacity** per survey (KSC: its level, 1–3), brightest first.
  The report adds a **hint** for bodies detected beyond the capacity and for faint signals just beyond reach.
- **Sky:** one sky, the home world's, in 8 sectors of 45° of ecliptic longitude, seen from the home world for every
  instrument; a moon is in its planet's sector; the home system is only surveyed as surroundings. Every instrument can also
  survey the **surroundings** of the planetary system it is in (KSC: the home system). Level 1 surveys only the
  surroundings; sectors unlock at level 2. A body Observed with undiscovered moons within reach shows **faint companions**.
- **Instruments** (KSC Observatory, v0.2 telescopes, v0.8 CactEye optics) declare reach, speed and confirmation
  capacity and report where they are; magnitudes are computed from that position. Each instrument runs one
  activity at a time (one *thread*). An activity can use a **group** of free instruments able to do it: speeds add
  up; reach and capacity are the best member's, never summed. An instrument inside another planet's sphere of
  influence surveys that planet's surroundings, not the home sky.
- **Time is free, attempts are not.** KSP has free time warp, so the real cost is funds per attempt: informed play
  spends less per discovery, guessing spends more. Pressure in time comes from transfer windows and, in v0.3,
  contract deadlines.
- **Rewards are reputation and science, never funds,** as in stock: funds buy attempts, discoveries pay in prestige
  and data, and reputation turns into funds through better contracts. Each body's reward scales with the science
  value the game (and planet packs, through Kopernicus) already gives it, so it follows the game's own progression,
  and is paid in parts as the body advances: on Resolved, reputation (the announcement) and a small part of the
  science; on Surveyed, a larger part; on Characterized, the largest (by default 10% / 30% / 60%). Stages skipped by
  the vessel rule pay nothing from Skywatch (the vessel already earns stock science there). All of a body's discovery
  science is recorded in one entry of the game's science archive, its observing campaign, which fills as the body advances.
- **Levels** (own levels, bought at the KSC Observatory building or in the Observatory window: funds in Career, science
  in Science mode; see `docs/specs/v0.1-ksc-building.md`):

| Level | Reaches magnitude | Surveys | Confirms per survey | Speed |
|---|---|---|---|---|
| 1 | 1 | surroundings only | 1 | 1× |
| 2 | 6 | surroundings and sectors | 2 | 1.5× |
| 3 | from the system (13 in stock) | surroundings and sectors | 3 | 2× |

  In stock: level 1 finds the hidden home moon; level 2 the inner planets, Duna and Jool, Ike most of the time and Gilly
  near its best; level 3 everything else: Dres, the moons of Jool and Eeloo, with Pol, the faintest, near Jool's best.
  **v0.1 is the first public release and aims at parity with ResearchBodies, so level 3 reaches every body of the loaded
  system, stock or planet pack:** its reach is the faintest body's magnitude at its closest plus 0.5, rounded up. v0.2
  decides whether the faintest go back to telescopes (see v0.2). The levels are a list in `Settings.cfg`.
- **Game modes:** Career pays funds and earns reputation and science; Science mode pays only time, earns science and buys
  levels with science; Sandbox and other modes have no discovery activities.
- **Contracts:** offered stock contracts that reference a body below Characterized are withdrawn; accepted ones
  are never touched.
- **Documentation:** the game must be playable without reading anything (test: a new player finds the hidden home
  moon in ten minutes). Depth lives in the KSPedia (if mods can add pages), a player guide (the GitHub wiki, built from the KSPedia's texts) and a
  settings reference (`docs/settings.md`), updated with each v0.1 slice.
- Default numbers (costs, rewards, durations) live in `GameData/Skywatch/Settings.cfg`; details in the specs.

# Rough roadmap

## Phase 1 — ResearchBodies parity

- **v0.01 - First Light:** Foundational work. Per-body discovery state + save persistence, hiding bodies according to state (tracking station, map view, flight), early Observatory UI (floating window).

*Early Alpha Phase - features are built iteratively, lots of bug fixing and feedback collection*

- **v0.1 - Galileo:** core loop for Celestial Body Discovery from the KSC Observatory (wide-field survey → Unknown/Resolved/Surveyed/Characterized). Observatory upgrade levels with *meaningful* effects (range, survey speed) — not just contract gating.
    - *Design requirement:* discovering the hidden home moon (see "Initial states") must be cheap and quick with the level-1 Observatory — close to guaranteed on the first survey. In stock that moon is Minmus, the classic early-career science farm; early progression must never stall on it.
    - Stock contracts that name hidden bodies (exploration, world firsts) must be filtered. Since a home moon is hidden from the first day of a new game, this applies from the start of the game, not only to far-away bodies.
    - Built in three playable slices, each with its own spec, plus the contract filter in parallel (it also fixes a leak of the hidden home moon that exists in v0.01):
        1. **Surroundings** — `docs/specs/v0.1-survey-surroundings.md`: the observation model in Core, the KSC Observatory as an instrument (level 1), surveying the home system, the confirmation capacity and hints, reports, the Resolved reward share, saves. The hidden home moon can be found.
        2. **Observe and study** — `v0.1-observe-study.md` and `v0.1-body-profile.md`: Observe, Study, the observation profile, the closest-approach prediction, the Surveyed and Characterized reward shares.
        3. **The sky** — `v0.1-sky-sectors.md`: sky sectors and the sky strip, what levels 2–3 unlock, faint companions,
           region history, the Observatory's dark skin, balancing (prices included); buying levels is in
           `v0.1-ksc-building.md`.
        - In parallel: `v0.1-contract-filter.md`, and the R&D science archive (`v0.1-archive-visibility.md`): it lists
          every body today; it should list a body only from visible Resolved (name known).
    - In parallel: the **KSC Observatory building** (`v0.1-ksc-building.md`): a clickable Observatory near the Tracking
      Station with a placeholder model per level, levels bought through its stock facility menu or the window (the
      purchase rule and the level list live there), the toolbar button as its fallback in the Space Center, and
      Skywatch disabled when ResearchBodies is installed.
    - **Options per save** (`v0.1-per-save-options.md`): implemented (discovery on/off, the home star's planets known at
      start, contract filter, rewards and prices factors, in the stock difficulty settings). In-game checks by hand done.
    - Before publishing: **release readiness** (`v0.1-release-readiness.md`: translation, KSPedia pages, the release
      package, final validation), and the Observatory's final art and placement at the KSC.
- **v0.2 - Hubble:** discovery telescope parts (orbital), needed for faint bodies (in stock: Eeloo, Bop and Pol, which the KSC's level 3 provisionally reaches in v0.1). Each telescope is an instrument with its own reach (from its aperture, above the atmosphere), its own thread and its position: a telescope sent to another planet surveys that planet's surroundings. Groups of instruments, tech tree placement. To decide then: pointing and power, a member lost during an activity, whether results need a connection home, whether the KSC's level 3 goes back to a reach below Eeloo, Bop and Pol (players of v0.1 may not have found them yet) or keeps it and telescopes bring speed, threads and close surroundings instead, what a remote survey costs, and whether a telescope orbiting the star (in no surroundings) surveys the home sky's sectors.
- **v0.3 - Pioneer:** contracts & career progression for discovery, further difficulty settings (the basic options per save moved to v0.1). Contracts should be worth doing (a known weak spot of ResearchBodies). To decide then: importing ResearchBodies saves (and whether stock science already in a save reveals its body), and a level rule for Sandbox with hidden bodies.

**Milestone: ResearchBodies replacement.** A player can drop ResearchBodies for Skywatch and keep the same core experience.

## Phase 2 — Deep Sky (what no other mod does)

- **v0.4 - Kepler:** core loop for Deep Sky Observation (sky regions, anomalies, Focused Observation, Object Characterization). Anomalies are a new target kind of the v0.1 survey rules (see `docs/decisions.md`). To decide then: gradual science (a sequence of short activities, or activities with progress milestones).
- **v0.5 - VLA:** ground observatory capability (base parts, Kerbal Konstructs interop). Ground bases are instruments with a position on a body's surface, like the KSC. Radio instruments may need a reach per observation type instead of the single optical reach.

*Solid Alpha phase - move from core building to work on public feedback and enrichment of existing features*

- **v0.6 - Gaia:** deepen deep sky loop - more observable entities, star diversity, new observatory UI (full screen), sky map. The sky map needs a two-dimensional region kind; star diversity may need star luminosity in the magnitude. A top-down system view next to the sky strip, to explain oppositions. Interstellar discovery (planet packs with other star systems): finding planets of other stars, star luminosity in the magnitude, binaries; until then other stars follow the body rules.

## Phase 3 — Interop & expansion

- **v0.7 - Magellan:** expand *celestial body* loop into “intel”. Synergy with SCANsat.
- **v0.8 - Interop:** CactEye, planet packs, other mods (see Mod Interop below; Astrogator, Principia and Bureaucracy are
  already in v0.1, `docs/specs/v0.1-compat-layer.md`). Observatory level 4 for planet packs; upgrades
  that take time (Kerbal Construction Time) for the Observatory. ModuleManager patches with tuned Observatory levels for
  popular planet packs (candidates: OPM, JNSQ, GPP, RSS), built from the `balance` report.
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
- Magnitude refinements: albedo, phase, solar elongation limit for ground instruments, star luminosity (matters in multi-star planet packs; revisit in v0.8).
- Pausing and resuming a long Study.
- Crediting a discovery to a kerbal ("discovered by …").
- Discovery by prediction (a planet's orbit perturbed by an unseen one points to a sector), like Neptune.
- Stacking images from several instruments to reach fainter magnitudes.
- Named sectors (Kerbal constellations); the sky map arrives in v0.6.
- Full biome list of a body as an observation result: revisit with v0.7 (intel, SCANsat synergy).
- KSC Observatory: destruction and repair ("a destroyed Observatory starts nothing"), its own music and the telescope
  animation (ResearchBodies had both), final art, and the stock building picker entry if v0.1 research finds it unsafe.
- KSC Observatory building-list button: the plate already follows the stock buttons (rounded, steel blue, same margin),
  but the mark is still a ring with a dot drawn in code. Improve it with a real glyph (an observatory dome or telescope)
  drawn like the stock marks, as a texture file with its own hover, active and disabled variants, and the same glyph
  for the toolbar button.
- Observatory window in Unity UI (uGUI) instead of IMGUI, for a stock look. The texts and data already live outside the
  drawing (`BodyDetails`, `StatusPanel`, `SkyBand`), so only the drawing would be rewritten. Start with a 1–2 day
  prototype that answers three questions: do the sky band and eyepiece (free-form drawing) work well in uGUI; do
  AssetBundles built with Unity 2019.4 load in KSP and in KSP Retooled; and can uGUI built in code with the stock skin
  (`UISkinManager`) avoid AssetBundles altogether. SCANsat (AssetBundle prefabs) and Astrogator (stock `DialogGUI`)
  are the references. Not for performance: the IMGUI window already allocates nothing in OnGUI.
