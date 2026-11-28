---
name: feature
description: Planejar e implementar uma feature do roadmap, passo a passo
argument-hint: "<descrição da feature ou caminho de um spec em docs/specs/>"
disable-model-invocation: true
---

Feature pedida: $ARGUMENTS

Siga este fluxo, parando onde indicado:

1. **Contexto.** Se o argumento for um spec em `docs/specs/`, leia-o inteiro: ele é a referência
   (regras, casos-limite, critérios de aceite, fora de escopo). Leia `docs/roadmap.md` e diga em qual
   fase/versão a feature cai. Se for de uma fase futura em relação à "Fase atual" do CLAUDE.md, avise e
   pergunte se devo seguir. Se o spec contradisser o roadmap ou `docs/decisions.md`, pare e me pergunte.
2. **Pesquisa.** Para tudo que tocar a API do KSP, use o subagente `ksp-api-researcher`
   (inclua "como o ResearchBodies faz isso?" quando fizer sentido). Não planeje em cima de API não verificada.
3. **Plano** (curto, em português):
   - o que vai para o Core (regras + testes) e o que vai para a camada KSP;
   - arquivos a criar/alterar;
   - riscos (cenas, timing, planet packs, saves existentes);
   - como vou testar no jogo, incluindo botões novos na DevWindow e self-tests `[SELFTEST]` que ajudem;
   - quais critérios de aceite do spec (se houver) cada passo cobre.
   **Pare e espere minha aprovação.**
4. **Implementação**, em passos pequenos: primeiro Core + testes (`dotnet test tests/Skywatch.Core.Tests`),
   depois a camada KSP. O hook compila a cada edição e o hook de Stop roda os testes; mantenha tudo verde.
5. **Fechamento:**
   - adicione os passos de teste in-game em `docs/test-checklist.md`;
   - registre decisões relevantes em `docs/decisions.md`;
   - rode você mesmo a parte mecânica com `tools/autotest.sh` (roteiro novo em `src/Skywatch.TestDriver`) e analise
     resultado, log e screenshots (ver CLAUDE.md, fluxo, item 3);
   - me diga exatamente o que ainda preciso testar à mão no jogo, se houver algo, e o que procurar no log;
   - se houver spec, liste cada critério de aceite como atendido / não atendido / só verificável no jogo;
   - sugira uma mensagem de commit (inglês), mas não faça o commit.
