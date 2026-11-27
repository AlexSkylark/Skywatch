---
name: ingame-test
description: Gerar o roteiro de teste in-game para as mudanças atuais
disable-model-invocation: true
---

Olhe as mudanças atuais (`git diff`, `git status`) e escreva um roteiro curto para eu testar no KSP de
desenvolvimento (`D:\KSP\KSP-Dev`, ou `D:\KSP\KSP-Dev-Planets` quando envolver planet packs):

- qual save usar (`skywatch-sandbox`, `skywatch-career-early`, `skywatch-career-late`) e em que cena começar;
- passos numerados, incluindo atalhos da DevWindow (Ctrl+Alt+W) quando ajudarem;
- o resultado esperado em cada passo, e as linhas `[Skywatch]` esperadas no log, incluindo os
  `[SELFTEST] PASS <check-id>` que devem aparecer;
- um caso de borda: salvar/recarregar, trocar de cena ou save antigo sem dados do Skywatch.

Acrescente o roteiro em `docs/test-checklist.md` na seção da versão atual.
