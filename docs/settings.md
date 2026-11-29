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
	@level1Reach = 2
}
```

## Observatory levels
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `level1Reach`, `level2Reach`, `level3Reach` | 1 / 5 / 9 | any number | Limiting magnitude: a body fainter than this is never found by the Observatory at that level. |
| `level1Speed`, `level2Speed`, `level3Speed` | 1 / 1.5 / 2 | above 0 | Multiplier on activity durations (higher is faster). |
| `level1Capacity`, `level2Capacity`, `level3Capacity` | 1 / 2 / 3 | 1 to 1000 | How many objects one survey can confirm. |
| `level1SurveyCost`, `level2SurveyCost`, `level3SurveyCost` | 1000 / 1500 / 2000 | 0 or more | Funds paid when a survey starts (Career only). |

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
| `observeCost` | 1000 | 0 or more | Funds paid when an observation starts (Career only). |
| `studyCost` | 2000 | 0 or more | Funds paid when a study starts (Career only). |

## Rewards
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `scienceBase` | 15 | 0 or more | Total discovery science of a body = `scienceBase` × its in-space-high science multiplier; the cap of its observing campaign in the science archive. |
| `reputationBase` | 3 | 0 or more | Reputation when a body's orbit is determined = `reputationBase` × the same multiplier (Career only). |
| `shareResolved` | 0.1 | 0 to 1 | Part of the science paid when the orbit is determined. |
| `shareSurveyed` | 0.3 | 0 to 1 | Part paid when the body is observed. |
| `shareCharacterized` | 0.6 | 0 to 1 | Part paid when the body is studied. |
| `defaultScienceValue` | 1 | above 0 | Multiplier used when a body has no science values. |

Both rewards are multiplied by the game's difficulty settings for science and reputation gains. Stock reputation
also slows down as reputation grows.

## Contracts
| Key | Default | Valid range | Meaning |
|---|---|---|---|
| `filterContracts` | true | true or false | Removes offered contracts that name a body not yet Characterized. Accepted contracts are never touched. |
