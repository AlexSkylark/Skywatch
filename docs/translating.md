# Translating Skywatch

Skywatch ships with English (`en-us`), Spanish (`es-es`), French (`fr-fr`) and Brazilian Portuguese (`pt-br`). Every
translation except English was made with AI; a native speaker has reviewed the Portuguese, while the Spanish and French have
not been reviewed yet. **Corrections and new languages are welcome**: open an issue or a pull request with the changed file.

## How the files work

- Texts live in `GameData/Skywatch/Localization/<code>.cfg`, one language per file, each shaped as
  `Localization { <code> { #LOC_Skywatch_... = text } }`. The game reads them with the rest of `GameData`; the mod needs no
  code change for a new language. The game picks the file by the language it runs in (`es-es`, `fr-fr`, `pt-br`, ...).
- `en-us.cfg` is the source. A translation keeps **the same keys in the same order**, so two files can be compared side
  by side. A key a translation lacks reads in English.
- The comment above each key in `en-us.cfg` says where the text shows, how much room it has and what each `<<1>>`,
  `<<2>>`... is. Keep every parameter, and use each one.
- Start the file with the notice that it was made with AI (copy it from `es-es.cfg`).

## Rules for a value

- No `//` inside a text (the game reads it as a comment), no `{` or `}`, no `#LOC_` inside a value.
- A value is trimmed: it cannot start or end with a space. Write ` ` for a no-break space.
- Only characters that the window's fonts have: Latin letters with accents (Latin-1 and Latin Extended-A, without
  `Ţ ţ ĳ ſ`), and `· − – — … ’ “ ” €`. French uses the ordinary no-break space (` `) before `: ; ? !` and inside
  `« »`, not the narrow one (no font has it).
- **Plurals** use three forms, always: `<<1[zero form/one form/other form]>>`. The first form is used for 0, the second
  for 1, the third for every other number (2, 3, 5, 11, 21, 101...). Write each form your language needs: French reads
  "0 jour" as singular, so the first slot is `jour`.
- **Names** of bodies and biomes come from the game and are not translated. Write sentences where a name stands alone,
  without an article or a contraction attached (apposition: "l'orbite autour de la planète <<1>>", "o raio do planeta
  <<1>>"). For French, `de <<1>>` is fine: the game elides it by itself (`d'Eeloo`).
- **Numbers** are written by the mod; the `Format_GroupSeparator` and `Format_DecimalSeparator` keys set the separators
  (French: no-break space and comma; Spanish and Portuguese: dot and comma).
- The classification code (`R5ao`) is a symbol and stays the same in every language. Its legend is translated.
- **Report sentences** come in sets of five: 1-3 are plain, 4-5 are lighter (a joke or an aside). Keep that split, and
  adapt the lighter ones to what is funny in your language instead of translating word for word.
- Register: labels short and neutral; reports read as an observatory's logbook, impersonal, never addressing the player.

## Glossary

One fixed translation per term and language; use it everywhere. Terms marked * come from the game's own dictionary in that
language, so they match the stock interface.

| English | Meaning in Skywatch | es-es | fr-fr | pt-br |
|---|---|---|---|---|
| Observatory, KSC Observatory | the building and its instrument | Observatorio, Observatorio del KSC | Observatoire, Observatoire du KSC | Observatório, Observatório do KSC |
| Survey (action, noun) | look at a region for moving objects | Rastreo | Balayage | Varredura |
| Observe / Study | the two actions on a known body: learn what it is / chart it for flights | Observar / Estudiar | Observer / Étudier | Observar / Estudar |
| Unknown | not yet known | Desconocido | Inconnu | Desconhecido |
| Resolved | its orbit is known | Localizado | Repéré | Localizado |
| Surveyed | it was observed: what kind of world it is | Observado | Observé | Observado |
| Characterized | it was studied: charted for flights | Caracterizado | Caractérisé | Caracterizado |
| surroundings | the home world's own neighbourhood | entorno | environs | vizinhança |
| sector (of the sky) | one of 8 slices of the sky by longitude | sector | secteur | setor |
| magnitude, reach | brightness as astronomers count it (higher is fainter); the faintest magnitude the instrument sees | magnitud, alcance | magnitude, portée | magnitude, alcance |
| faint companions / traces / signals | hints left by a survey or an observation | compañeros tenues / rastros tenues / señales tenues | compagnons faibles / traces faibles / signaux faibles | companheiros tênues / vestígios tênues / sinais tênues |
| observing campaign | the archive entry gathering a body's science | campaña de observación | campagne d'observation | campanha de observação |
| eyepiece | the zoomed view | ocular | oculaire | ocular |
| opposition | the point opposite the star | oposición | opposition | oposição |
| home world | the body the KSC stands on (never "planet": it can be a moon) | mundo natal | monde d'origine | mundo natal |
| classification | the profile's heading | clasificación | classification | classificação |
| prominent terrain | the biome covering the largest share | terreno predominante | terrain dominant | terreno predominante |
| level, speed, capacity | the Observatory's stats | nivel, velocidad, capacidad | niveau, vitesse, capacité | nível, velocidade, capacidade |
| funds* | the word is used in sentences ("not enough funds"); an amount is written with the game's funds icon and no word | fondos | fonds | fundos |
| science* | | ciencia | science | ciência |
| reputation* | | reputación | réputation | reputação |
| Mission Control* | | Centro de Control de Misión | Centre de contrôle de mission | Controle da Missão |
| Astronaut Complex* | | Complejo de Astronautas | Complexe des astronautes | Complexo de Astronautas |
| R&D* | | I+D | R&D | P&D |
| Tracking Station* | | Centro de Seguimiento | Station de suivi | Estação de Rastreamento |
| kerbal* | | kerbal | kerbal | kerbal |

The terms marked * were written from memory of the game's translations, and the dev install holds only English. Check
them against `GameData/Squad/Localization/dictionary.cfg` of each language when it is at hand, and fix this table and
the files together.

## Checks

`dotnet test tests/Skywatch.Core.Tests` reads the localization files as text and fails when: a key is missing or extra,
a `<<n>>` parameter differs from the English one, a text holds `//`, braces or a character the fonts lack, a plural
bracket has fewer than three forms, or the notice is missing. In the game, set `SHOW_TRANSLATION_KEYS_ON_SCREEN = True` in
`settings.cfg` to see the key of every text, and run `bash tools/autotest.sh languages` to walk every language at several
UI scales.

## Line for the release post

> Skywatch is available in English, Spanish, French and Brazilian Portuguese. The Spanish, French and Portuguese texts were
> made with AI, and only the Portuguese has been reviewed by a native speaker: corrections and new languages are very welcome, see
> `docs/translating.md` in the repository.
