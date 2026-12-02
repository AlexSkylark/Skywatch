# Player guide

In Career and Science games most of the sky starts unknown. The Observatory (a building near the Tracking Station in
the Space Center, and a toolbar button in the Tracking Station) is how you find it.

At the KSC, a left click on the building opens the Observatory window and a right click shows its facility menu.

## Magnitude and reach
**Magnitude** says how bright a body looks from the home world: the higher the number, the fainter the body. It changes
with time, as bodies move closer and farther away. The Observatory **reaches** a magnitude: anything fainter than that
is out of sight until it comes closer, or for good with this instrument.

## Three steps
| Step | Action | What you learn |
|---|---|---|
| Unknown → Resolved | **Survey the surroundings or a sector** | The body's name and orbit. |
| Resolved → Surveyed | **Observe** | What kind of world it is. The body appears on the map. |
| Surveyed → Characterized | **Study** | A chart good enough for a flight: the body can be targeted. |

A survey is a chance, not a guarantee. Every body within reach has its own chance to be found: the brighter it is, the
better. Near the reach a survey can miss a body; well within it, almost never. A survey confirms a few objects,
brightest first, and a better Observatory confirms more. The report says what to try next: "More moving objects await
follow-up" means more were detected than could be confirmed, so survey the same place again; "Faint traces near the limit"
means something is just beyond reach, so wait for a better moment or a better instrument.

A vessel that enters a body's sphere of influence charts it at once.

Select a body in the Observatory to Observe or Study it. A moon waits for its planet: observe the planet before its
moons, and study it before studying them.

The Observatory does one thing at a time. Activities always finish unless you **cancel** them (no refund). The stock
alarm clock stops time warp when one ends. Faint bodies take longer; long orbits make long studies.

If a vessel reaches a body while you are observing or studying it, the activity stops: the body is already charted.

## The sky
From level 2 the Observatory surveys the sky in 8 sectors. The sky strip shows the star and every body you know where
it is today. Inner planets never stray far from the star; outer planets are closest, and brightest, opposite it (the
dashed line). Each sector remembers its last survey: a '~' means it left a hint worth following. While the strip is greyed,
sectors are not available yet: the Observatory surveys only the home world's surroundings until it is upgraded.

A hollow ring is a body whose orbit you know; a filled dot is one you have observed. Hover a mark for its name and
moons.

## Moons
A moon is found after its planet. Once you have observed a planet, '· faint companions' means it has moons within the
Observatory's reach: survey its sector again. Studying the planet first makes them easier to confirm. Small or distant
moons need a better instrument: "Faint traces near it" means something may be there, but seeing it will need one.
Moons of the home world are found by surveying its surroundings, which can always be surveyed.

## Upgrading the Observatory
Click the Observatory at the KSC, or use its window, to buy the next level: funds in Career, science in Science mode.
A higher level reaches fainter bodies, confirms more objects per survey and works faster. An activity already running
keeps the level it started with.

Skywatch cannot be used together with ResearchBodies: while that mod is installed, Skywatch stays off.

## When to look
Each known body shows its **best** moment: how bright it will be at its next closest approach and how many days away
that is. A body that is too faint today may be within reach then.

## The classification code
| Part | Meaning |
|---|---|
| `R` or `G` | Rocky (has a solid surface) or gaseous. |
| Digit | Size. The home world is 5; each step doubles or halves the radius. |
| `a` | An atmosphere was detected. |
| `o` | An ocean was detected. |

## Costs and rewards
In Career, surveys, observations and studies cost funds and pay science; surveys also pay reputation. In Science mode
they cost only time and pay science.

All the science earned for a body is kept in one entry of the science archive in the R&D building, its **observing
campaign**. It fills as the body advances (a tenth when its orbit is determined, 40% once observed, full once studied),
and each step pays only once.

The archive lists a body once its orbit is determined. Results you already had about a body that is still undiscovered
stay in your save and appear when the body is found.

## Contracts
Mission Control only offers contracts about bodies the Observatory has studied (or that a vessel has reached).
Contracts you already accepted stay as they are.

## Options of a save
Skywatch adds a section to the game's difficulty settings (new game dialog, and the settings of the pause menu in a
running game). Career and Science mode show it; Sandbox does not.

| Option | What it does | Changed |
|---|---|---|
| Discovery | Off: every body starts known, the Observatory offers no activities and no discovery reward is paid. | When the game is created |
| Planets known at start | The planets of your star start with name and orbit known (Resolved); observe and study them to go further. | When the game is created |
| Hide contracts about unknown bodies | Career only. Off: Mission Control offers everything. | Any time |
| Discovery rewards | 25% to 300% of the science and reputation discoveries give. | Any time |
| Observatory prices | 25% to 300% of the cost of surveys, observations, studies and levels, on top of the funds penalty of the difficulty. | Any time |

In a running game the first two are shown greyed, so you can see how the save was made. A save made before the options
plays as before: discovery on, the other toggles at their defaults, both factors at 100%. The stock difficulty presets
do not set these options.
