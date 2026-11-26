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
