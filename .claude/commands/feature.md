---
description: Planejar e implementar uma feature do roadmap, passo a passo
argument-hint: <descrição da feature>
---

Feature pedida: $ARGUMENTS

Siga este fluxo, parando onde indicado:

1. **Contexto.** Leia `docs/roadmap.md` e diga em qual fase/versão esta feature cai. Se for de uma fase
   futura em relação à "Fase atual" do CLAUDE.md, avise e pergunte se devo seguir.
2. **Pesquisa.** Para tudo que tocar a API do KSP, use o subagente `ksp-api-researcher`
   (inclua "como o ResearchBodies faz isso?" quando fizer sentido). Não planeje em cima de API não verificada.
3. **Plano** (curto, em português):
   - o que vai para o Core (regras + testes) e o que vai para a camada KSP;
   - arquivos a criar/alterar;
   - riscos (cenas, timing, planet packs, saves existentes);
   - como vou testar no jogo, incluindo botões novos na DevWindow se ajudarem.
   **Pare e espere minha aprovação.**
4. **Implementação**, em passos pequenos: primeiro Core + testes (`dotnet test tests/Skywatch.Core.Tests`),
   depois a camada KSP. O hook compila a cada edição; mantenha o build verde.
5. **Fechamento:**
   - adicione os passos de teste in-game em `docs/test-checklist.md`;
   - registre decisões relevantes em `docs/decisions.md`;
   - me diga exatamente o que testar no jogo e o que procurar no log;
   - sugira uma mensagem de commit (inglês), mas não faça o commit.
