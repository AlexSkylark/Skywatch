---
paths:
  - "src/Skywatch/**"
---

# Camada KSP (`src/Skywatch/`) — armadilhas de KSP/Unity/Mono

- **Null do Unity:** para `UnityEngine.Object` (MonoBehaviour, GameObject, Part, CelestialBody…) use
  `== null` / `!= null`. **Nunca** `?.`, `??` ou `is null` — eles ignoram o null sobrecarregado do Unity.
- **GameEvents:** todo `GameEvents.X.Add(handler)` precisa de `Remove` correspondente em `OnDestroy`.
- **Desempenho:** nada de alocação/LINQ em `Update`, `FixedUpdate` ou `OnGUI` que rodam todo frame.
- **Persistência:** só via `SkywatchScenario` (`OnSave`/`OnLoad`). Dados corrompidos geram warning, nunca exceção.
- **Exceções:** callbacks do KSP (OnLoad, eventos, patches) devem ter try/catch com `Log.Exception` —
  uma exceção não tratada pode quebrar o save do jogador.
- **Harmony:** um arquivo por método alvo em `src/Skywatch/Patches/`, com comentário dizendo o que o patch
  muda e por quê. Prefira Postfix a Prefix; Prefix que retorna false só com justificativa.
- **Logs:** sempre pela classe `Log` (prefixo `[Skywatch]`). `Log.Debug` para detalhes de desenvolvimento.
- **Tradução, não regra:** se você estiver escrevendo uma regra de jogo aqui, ela pertence ao Core, com teste.

## Ferramentas de dev no jogo
- `DevWindow` (só em Debug, Ctrl+Alt+W): força estados de descoberta. Quando uma feature precisar de
  atalho para teste, adicione um botão lá.
- Saves de teste no KSP de dev: `skywatch-sandbox`, `skywatch-career-early`, `skywatch-career-late`.

## Self-tests in-game (só em Debug)
Comportamento que só dá para verificar com o jogo rodando ganha uma checagem automática em `#if DEBUG`
que escreve no log, para `tools/lastlog.sh` resumir sem o Alex precisar descrever o que viu:
- Formato exato: `Log.Info("[SELFTEST] PASS <check-id>")` ou `Log.Warn("[SELFTEST] FAIL <check-id>: <detalhe>")`.
  `<check-id>` é kebab-case e estável (ex.: `unknown-bodies-hidden-in-map`).
- A checagem só lê o estado do jogo; nunca altera nada. Nunca roda em Release.
- Ao adicionar uma, registre o `<check-id>` e quando ela roda em `docs/test-checklist.md`.
- Detalhes e lista inicial em `docs/specs/v0.01-debug-selftests.md`.
