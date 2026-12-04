# Contributing to Skywatch

Thanks for helping. Skywatch is still in development toward its first release, v0.1 "Galileo", and bug reports,
translation fixes and code are all welcome.

## Before you start

- **Bugs and ideas:** open an [issue](https://github.com/AlexSkylark/Skywatch/issues). For a bug, attach `KSP.log` and
  list your installed mods.
- **Code:** for anything bigger than a small fix, open an issue first so we can agree on the approach. The design follows
  the roadmap in the [README](README.md#roadmap), and features planned for later versions wait their turn.
- **Translations:** see [docs/translating.md](docs/translating.md). No issue needed; a pull request with the changed file
  is enough.

## Design rules

These come from the design and are not negotiable:

1. **A telescope is an abstraction, not a part.** Observation capability comes from `IObservationProvider` /
   `ObservationCapability`. Never tie logic to a specific part: other mods' telescopes plug in through patches.
2. **Planet-pack safe.** Never use stock body names (Kerbin, Mun, Duna...) in logic. Use `FlightGlobals.GetHomeBody()`,
   `referenceBody` and `bodyName`. Stock names may appear only in tests, next to invented names.
3. **Asteroids and comets are out of scope.** Don't touch the stock spawn system.
4. **Don't reimplement** what CactEye or SCANsat already do.

## Architecture

```
src/Skywatch.Core/   game rules, with no KSP or Unity references (builds for net472 and net8.0)
src/Skywatch/        thin KSP layer: scenario, addons, part modules, Harmony patches, UI
tests/               unit tests for Core and for the localization files
```

**Every new game rule goes into `Skywatch.Core`, with a unit test.** The KSP layer only translates: game objects into Core
types, saves into Core state, game events into Core calls.

## Code rules

The mod runs on Unity 2019.4's Mono runtime (.NET Framework 4.x API, C# 12).

- No .NET Core-only APIs (`Span`, `HashCode`, `string.Contains(char)`...), no default interface methods, no
  `record`/`init`.
- For `UnityEngine.Object` (MonoBehaviour, GameObject, Part, CelestialBody...) use `== null` / `!= null`, never `?.`,
  `??` or `is null`: they skip Unity's overloaded null.
- Every `GameEvents.X.Add(handler)` has a matching `Remove` in `OnDestroy`, and handlers are instance methods.
- No allocations or LINQ in `Update`, `FixedUpdate` or `OnGUI`.
- Save data goes only through `SkywatchScenario` (`OnSave`/`OnLoad`). Bad data logs a warning, never throws.
- KSP callbacks (load, events, patches) catch exceptions and log them with `Log.Exception`: an unhandled exception can
  break a player's save.
- Harmony: one file per target method in `src/Skywatch/Patches/`, with a comment saying what the patch changes and why.
  Prefer a Postfix. A Prefix that returns `false` needs a reason in the pull request.
- Log through the `Log` class (`[Skywatch]` prefix).
- **Don't guess the KSP API.** Before using a KSP class, method, field or event, confirm it exists in KSP 1.12.5's
  `Assembly-CSharp.dll`.
- **Never commit decompiled game code.** Code from other mods is only fine when their license allows it; name the source
  in the pull request.
- Follow `.editorconfig`. Code, comments, logs and commit messages are in English.

## Build and test

Build steps are in the [README](README.md#building-from-source). Before opening a pull request:

- `dotnet test tests/Skywatch.Core.Tests` passes. CI runs it on every pull request, but it cannot build the KSP layer (the
  game's DLLs can't be uploaded), so also run `dotnet build Skywatch.sln` locally.
- Try the change in KSP 1.12.5 and say in the pull request what you did and what you saw.

Leave build files (`*.csproj`, `Directory.Build.props`), `tools/` and `.github/` alone unless the change needs it, and
explain why if it does. Those parts are reviewed separately before anything from the pull request is built.

## Pull requests

- One topic per pull request, kept small. Fork, make a branch and open the pull request against `main`.
- Fill in the template.
- Pull requests are squash-merged. Small adjustments may be made after merging; for larger ones you'll be asked in the
  review.
- By contributing, you agree that your work is released under the project's [MIT License](LICENSE).

## Using an AI coding assistant

If you work with an AI coding assistant, you can paste the prompt below into it, in your clone of the repository, before
opening the pull request. It checks your change against this guide and drafts the description. You are still responsible
for the change: read the diff yourself.

Before pasting it, replace the four fields in square brackets at the top of the prompt:

- `[WHAT THE CHANGE DOES]`: one or two sentences in your own words, for example "Fixes the Observatory window
  showing the wrong survey time after loading a save".
- `[ISSUE NUMBER]`: the issue the change answers, for example `#12`. Write `none` for a small fix or a translation.
- `[HOW I TESTED IN GAME]`: what you did in KSP 1.12.5 and what you saw, for example "Career save, surveyed the
  surroundings at level 1, saved and reloaded: the timer kept counting". Write `not yet` if you haven't tried it.
- `[OTHER MODS INSTALLED]`: the mods in your test install, or `none`.

The assistant uses these to check that the diff does what you say and to fill in the pull request description; it
doesn't invent test results.

```
You are preparing my changes to the Skywatch mod (Kerbal Space Program 1.12.5) for a pull request to
AlexSkylark/Skywatch. Don't commit, push or open the pull request: report to me, and fix only what I approve.

About my change:
- What it does: [WHAT THE CHANGE DOES]
- Issue: [ISSUE NUMBER]
- How I tested it in game: [HOW I TESTED IN GAME]
- Other mods installed: [OTHER MODS INSTALLED]

1. Read CONTRIBUTING.md and README.md. If my change touches GameData/Skywatch/Localization/, read
   docs/translating.md too. Treat them as the rules of this repository.
2. Find my changes against the upstream main branch (fetch it if needed), plus any uncommitted changes.
3. Check the diff against "Design rules", "Architecture" and "Code rules" in CONTRIBUTING.md. List every
   problem with file:line and a suggested fix.
4. For every KSP or Unity member the change uses, say whether you confirmed it exists in KSP 1.12.5 and how.
   If you can't confirm it, say so; don't assume. Point out any code that looks copied from the decompiled
   game or from another mod.
5. List changes to *.csproj, Directory.Build.props, tools/ or .github/, and say whether each one is needed.
6. Run `dotnet test tests/Skywatch.Core.Tests` and, if KSP_ROOT is set, `dotnet build Skywatch.sln`.
   Report the results.
7. Check that the diff does what I said it does, and nothing else. If it does more than one thing, suggest
   how to split it.
8. Draft the pull request description from .github/pull_request_template.md, using what I wrote above. Use
   only the in-game testing I described; if I wrote "not yet", leave that section unchecked and say so.
   Never invent test results.
```
