# Settings reference

Skywatch reads its tunable numbers from one node, `SKYWATCH_SETTINGS`, in `GameData/Skywatch/Settings.cfg`. Every value
is optional: a missing value keeps its built-in default. A value that is not a number, or is outside its valid range,
also keeps the default, and `KSP.log` shows a `[Skywatch] Settings:` warning naming it. Unknown keys are reported the
same way. Numbers use a dot as the decimal separator.

The node is read through the game database, so ModuleManager patches apply. Example:

```
@SKYWATCH_SETTINGS
{
	@scienceBase = 10
	@LEVEL:HAS[#reach[1]] { @reach = 2 }
}
```

## Observatory levels
One `LEVEL` node per level inside `SKYWATCH_SETTINGS`, in order: the first node is level 1.

| Key | Defaults (levels 1 / 2 / 3) | Valid range | Meaning |
|---|---|---|---|
| `reach` | 1 / 6 / `auto` | any number, or `auto` | Limiting magnitude: a body fainter than this is never found by the Observatory at that level. `auto` is read from the loaded system (see below). |
| `speed` | 1 / 1.5 / 2 | above 0 | Multiplier on activity durations (higher is faster). |
| `capacity` | 1 / 2 / 3 | 1 to 1000 | How many objects one survey can confirm. |
| `surveyCost` | 1000 / 1500 / 2000 | 0 or more | Funds paid when a survey starts (Career only). Multiplied by the game's funds penalty and the save's *Observatory prices* option. |
| `upgradeFunds` | none / 75000 / 300000 | 0 or more | Price of buying the level in Career. Ignored in the first node. Multiplied by the game's funds penalty and the save's *Observatory prices* option; strategies apply after, as to stock facility upgrades. |
| `upgradeScience` | none / 100 / 250 | 0 or more | Price of buying the level in Science mode. Ignored in the first node. Multiplied by the save's *Observatory prices* option. |
| `sectors` | false / true / true | true or false | The level surveys the sky in 8 sectors. |

- `reach = auto` takes the magnitude of the loaded system's faintest body at its closest, adds 0.5 and rounds up to a
  whole number (13 in the stock system), so the level finds everything whatever planet pack is installed. It is computed
  from the orbits each time the game starts, never saved, and never below the level before it. Points a pack does not
  draw (barycenters) are not counted. Write a number to fix the reach instead.
- With no `LEVEL` node, the three default levels are used.
- A missing or invalid value in one of the first three nodes takes that level's default, with a warning.
- A fourth node (or later) has no defaults: every key must be there and valid, or it and the nodes after it are ignored.
  The exception is `sectors`, which is `false` when missing (and, in the first three levels, silently takes the default).
- A game saved at a level the list no longer has works at the highest one; the saved level is kept.

A patch that adds a fourth level:

```
@SKYWATCH_SETTINGS
{
	LEVEL
	{
		reach = 12
		speed = 2.5
		capacity = 4
		surveyCost = 3000
		upgradeFunds = 800000
		upgradeScience = 1200
		sectors = true
	}
}
```

## Planet packs
Levels are `LEVEL` nodes that a ModuleManager patch can change or extend. The default reaches and prices are balanced
for the stock system; a pack with fainter or farther bodies may want its own. The `balance` report (a development
tool, `bash tools/autotest.sh balance-planets`) shows what each level reaches in a pack.

Barycenters: a body a planet pack draws as nothing and that has no surface (a barycenter) is never something to find.
What orbits it is found as usual: the largest star or body around it stands in its place, the others are its companions;
the stars of a pair stand side by side, and a star found before its partner says that it swings around an unseen point.
The barycenter shows on the map once something orbiting it is known, as the pack draws it.

## KSC building
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `toolbarButton` | auto | auto or always | `auto`: no toolbar button in the Space Center while the building works. `always`: both. Use it if the building cannot be reached in your install. |

The building's model and its spot at the KSC are Skywatch's own and are not settings. The old keys `model` and
`modelScale` (in a `LEVEL`) and `buildingOffsetX`, `buildingOffsetY` and `buildingRotation` are gone; a file or patch
that still has them gets the usual unknown-key warning and is otherwise unaffected.

## Surveys
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `surveyBaseDays` | 4 | above 0 | Duration of a survey in game days (6 h or 24 h by game setting), before dividing by speed. |
| `chanceAtLimit` | 0.5 | 0 to 1 | Chance of finding a body exactly at the reach. |
| `chanceSlope` | 0.225 | 0 to 10 | Extra chance per magnitude of margin below the reach. |
| `chanceCap` | 0.95 | 0 to 1 | Highest chance of a survey finding one body. |
| `moonBonus` | 1.5 | 0 to 100 | Extra margin (magnitudes) for a moon of a fully characterized planet. Never makes a body beyond reach findable. |
| `faintSignalWindow` | 2 | 0 to 100 | Bodies up to this many magnitudes beyond reach produce the "faint signals" hint. |
| `theta0Arcseconds` | 10 | above 0 | Apparent size, in arcseconds, that is magnitude 0 at the home planet's distance from its star. |

## Observe and study
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `observeBaseDays` | 6 | above 0 | Days of an observation, before the margin factor and speed. |
| `studyBaseDays` | 30 | above 0 | Days of a study of a body whose orbit lasts one home year; other periods scale with the square root. |
| `studyMinDays` | 10 | 0 or more | Shortest study, before the margin factor. |
| `studyMaxDays` | 0 | 0 or more | Longest study, before speed; 0 means no limit. |
| `marginFactorAtLimit` | 2.5 | 1 to 1000 | Duration multiplier for a body exactly at the reach. |
| `marginFactorFullFrom` | 2 | above 0 | From this many magnitudes below the reach the multiplier is 1; linear in between. |
| `observeCost` | 1000 | 0 or more | Funds paid when an observation starts (Career only). Multiplied by the funds penalty and the save's price option. |
| `studyCost` | 2000 | 0 or more | Funds paid when a study starts (Career only). Multiplied by the funds penalty and the save's price option. |

## Rewards
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `scienceBase` | 15 | 0 or more | Total discovery science of a body = `scienceBase` × its in-space-high science multiplier; the cap of its observing campaign in the science archive. |
| `reputationBase` | 3 | 0 or more | Reputation when a body's orbit is determined = `reputationBase` × the same multiplier (Career only). |
| `shareResolved` | 0.1 | 0 to 1 | Part of the science paid when the orbit is determined. |
| `shareSurveyed` | 0.3 | 0 to 1 | Part paid when the body is observed. |
| `shareCharacterized` | 0.6 | 0 to 1 | Part paid when the body is studied. |
| `defaultScienceValue` | 1 | above 0 | Multiplier used when a body has no science values. |

Both rewards are multiplied by the save's *Discovery rewards* option (a body's discovery science and its campaign cap
follow it) and by the game's difficulty settings for science and reputation gains. Stock reputation also slows down as
reputation grows.

## Options of a save
Five options are chosen per save, in the *Skywatch* section of the game's difficulty settings, and are not in
`Settings.cfg`: discovery on or off, planets of the home star known at the start, hiding contract offers about unknown
bodies, a factor on discovery rewards and a factor on Observatory prices (25% to 300%). See [Save options](https://github.com/AlexSkylark/Skywatch/wiki/Save-options) in the wiki.
The old `filterContracts` key is gone; a `Settings.cfg` that still has it gets the usual unknown-key warning.
