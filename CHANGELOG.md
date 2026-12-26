# Changelog

## 0.1.2 (2026-12-26)

### Fixed
- With Bureaucracy's option to handle science on, the science of discoveries skipped its research queue and was added at
  once. It now goes through the queue and is paid out of the monthly budget. Fix by R-T-B.

## 0.1.1 (2026-12-25)

### Added
- With Kerbal Konstructs installed, the three Observatory models can be placed as statics. Configs by GER_Space.

### Changed
- The Observatory's base plate fills the plot between the Space Center's roads. New models by GER_Space.

### Fixed
- With Parallax Continued 1.1.0 or later, the Observatory's lawn and the bank around it were white.

## 0.1.0 "Galileo" (2026-12-24)

The first public release: the core loop of discovering celestial bodies from an Observatory at the Space Center.

### Added
- **Discovery in three steps.** Bodies are Unknown, Resolved (name and orbit), Surveyed (on your map, with an observation
  profile) or Characterized (ready to fly to). In Career and Science games most of the sky starts unknown; you start
  knowing the star, your home world and its most prominent moon. Sandbox starts with everything visible.
- **The KSC Observatory.** A building at the Space Center with three levels. Higher levels see fainter bodies, confirm
  more objects per survey and work faster, and unlock the sky in eight sectors. Levels are bought from the building's menu
  or from the Observatory window. Models by GER_Space.
- **Surveys, observations and studies.** Survey the surroundings of a world or a sector of the sky, observe what turns up
  and study it. A body too faint today may be within reach at its next closest approach, and the Observatory says when.
- **Clues.** Survey reports hint at faint signals and unseen companions.
- **Science and rewards.** Discoveries pay science and reputation, and each body gets its own observing campaign in the R&D
  science archive.
- **No spoilers.** Hidden bodies stay out of the Tracking Station, the map view, the science archive and new contracts,
  including contracts from Contract Configurator.
- **Planet packs.** Nothing is tied to the stock bodies; the top Observatory level adjusts to the system you installed.
- **Existing saves.** A body one of your vessels is already visiting is revealed automatically.
- **Options per save** in the stock difficulty settings: discovery on or off, whether the home star's planets are known at
  the start, the contract filter, and multipliers for rewards and Observatory prices.
- **Other mods.** Astrogator and Principia do not give away undiscovered bodies, and Bureaucracy builds the Observatory's levels
  from its construction budget.
- **Settings.** Costs, rewards, durations and Observatory levels in one config file that ModuleManager can patch.
- **KSPedia pages** that explain how discovery works.
- **Translations:** English, Spanish (`es-es`), French (`fr-fr`) and Brazilian Portuguese (`pt-br`). The Spanish, French
  and Portuguese texts were made with AI; only the Portuguese has been reviewed by a native speaker so far.

### Fixed
- Mission Control no longer rebuilds its lists over and over when Contract Configurator is installed: its contracts about
  undiscovered bodies are now refused while they are built. Thanks to R-T-B (#2).

### Known limits
- Skywatch stays off while ResearchBodies is installed.
- Prices and rewards are provisional.
