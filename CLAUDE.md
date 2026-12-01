# Skywatch — instruções para a IA

Skywatch é um mod para **Kerbal Space Program 1.12.5**: sucessor espiritual do ResearchBodies
(corpos celestes escondidos e descoberta progressiva), depois expandido com um loop de "Deep Sky".
Design completo e fases em `docs/roadmap.md`. **Leia o roadmap antes de propor qualquer feature.**

Converse comigo (Alex) em **português**. Código, comentários, nomes, logs e mensagens de commit em **inglês**.

## Fase atual
**Phase 1 → v0.1 "Galileo"**: loop de descoberta de corpos celestes a partir do Observatório da KSC
(varredura de campo amplo → Unknown/Resolved/Surveyed/Characterized), níveis do Observatório com efeitos
reais, perfil de observação em Surveyed. Design em `docs/roadmap.md` ("Discovery loop"). A v0.1 é feita
em três fatias com spec próprio, na ordem do roadmap: as fatias 1 (`docs/specs/v0.1-survey-surroundings.md`) e 2
(`docs/specs/v0.1-observe-study.md`) e, em paralelo, o filtro de contratos (`docs/specs/v0.1-contract-filter.md`)
o prédio do Observatório na KSC (`docs/specs/v0.1-ksc-building.md`, dono da compra de níveis) e a fatia 3
(`docs/specs/v0.1-sky-sectors.md`) estão implementados (os números de balanceamento são provisórios, ver
`docs/decisions.md`); e o arquivo de ciência do R&D (`docs/specs/v0.1-archive-visibility.md`) também, validado.
A v0.01 "First Light" está concluída e validada no jogo.
Não implemente nada de fases posteriores sem eu pedir. Atualize esta linha quando a fase mudar.

## Ambiente (máquina do Alex, Windows)
- KSP de desenvolvimento: `D:\KSP\KSP-Dev` (variável `KSP_ROOT`). Com planet pack: `D:\KSP\KSP-Dev-Planets`.
- Unity 2019.4.18f1, runtime Mono, API .NET Framework 4.x. A instalação de dev é "Development Build" (debugger do Rider).
- Repositório: `E:\Projetos\ksp-mods\Skywatch`. `GameData\Skywatch` do KSP de dev é uma junction para `GameData/Skywatch` deste repo.
- Material de referência (somente leitura): `D:\KSP\ksp-reference`
  - `ksp-decompiled/` — Assembly-CSharp decompilado (a API real do KSP)
  - `ksp-decompiled-firstpass/` — Assembly-CSharp-firstpass
  - `ResearchBodies/`, `Kopernicus/`, `SCANsat/`, `CactEye*/` — código-fonte de mods de referência

## Comandos
- Build completo (copia DLL+PDB para GameData): `dotnet build Skywatch.sln`
- Build sem copiar (KSP aberto trava a DLL): `dotnet build Skywatch.sln -p:KSPBT_CopyDLLsToPluginFolder=false`
- Testes: `dotnet test tests/Skywatch.Core.Tests`
- Log da última sessão do KSP: `bash tools/lastlog.sh` (`--full` mostra todas as exceções)
- Testes automáticos no jogo (abre e fecha o KSP sozinho): `bash tools/autotest.sh <cenário> [--release]` (lista em `docs/test-checklist.md`)

## Arquitetura
```
src/Skywatch.Core/   lógica pura — SEM referências a KSP/UnityEngine. Compila em net472 e net8.0.
src/Skywatch/        camada KSP fina: ScenarioModule, KSPAddon, PartModules, patches Harmony, UI.
                     Compila os fontes do Core dentro dele → o mod é UM único Skywatch.dll.
tests/               xUnit, só para o Core.
GameData/Skywatch/   o que o jogador instala. Plugins/ é gerado pelo build (não versionado).
tools/               scripts (lastlog, setup). Hooks e setup do Claude Code ficam em .claude/.
docs/                roadmap, decisões, specs/ (features especificadas), checklist de testes in-game.
```
Regra: **toda regra de jogo nova vai para o Core, com teste.** A camada KSP só traduz
(CelestialBody → BodyDescriptor, ConfigNode ↔ DiscoveryLedger, eventos do jogo → chamadas no Core).

## Restrições de design (do roadmap — não negociáveis)
1. **Telescópio é abstração, não peça.** Capacidade de observação vem de `IObservationProvider` /
   `ObservationCapability`. Nunca amarre lógica a uma peça específica (CactEye vai plugar via patch MM).
2. **Estado de descoberta é por corpo e compatível com planet packs.** Nunca use nomes de corpos stock
   (Kerbin, Mun, Duna…) em lógica. Use `FlightGlobals.GetHomeBody()`, `referenceBody`, `bodyName`.
   Nomes stock só podem aparecer em testes, ao lado de nomes inventados.
3. **Asteroides e cometas estão fora do escopo.** Não toque no sistema de spawn stock.
4. Não reimplemente o que CactEye ou SCANsat já fazem.

## API do KSP: não adivinhe
O conhecimento de modelos de IA sobre a API do KSP é irregular. **Antes de usar qualquer classe,
método, campo ou evento do KSP**, confirme que ele existe em `D:\KSP\ksp-reference\ksp-decompiled`
(use Grep). Para "como se faz X no KSP", procure primeiro como o ResearchBodies/Kopernicus fazem.
Para pesquisas maiores, use o subagente `ksp-api-researcher`. Se não encontrar, diga isso — não invente.
Nunca copie código decompilado do KSP para o repositório. Código do ResearchBodies: ver licença antes de reaproveitar.
**UX do stock por cima, arquitetura do Skywatch por baixo:** quando a experiência do ResearchBodies ou do stock é boa,
mantenha-a, mas com a regra no Core e Harmony nos pontos da UI do stock (regras de patch em `docs/decisions.md`). Um patch
que substitua um método grande do stock (prefix que devolve `false`) vai no plano, para eu decidir antes.

## Regras por área
Ficam em `.claude/rules/` e carregam sozinhas quando você mexe nos arquivos correspondentes:
`ksp-layer.md` (armadilhas de KSP/Unity, DevWindow, saves de teste, self-tests in-game) para `src/Skywatch/**`,
e `mono-runtime.md` (limites do runtime Mono) para `src/**/*.cs`.

## Verificação
- Um hook compila a solução depois de cada edição em `.cs`/`.csproj`. Erro de build → corrija antes de seguir.
- Um hook de Stop roda os testes do Core antes de você encerrar o turno, se Core/testes mudaram.
  Se ele bloquear, corrija o código ou o teste; nunca apague nem enfraqueça um teste para passar.
- O que só dá para validar no jogo ganha um self-test `[SELFTEST]` em Debug (ver `ksp-layer.md`).

## Fluxo de trabalho
0. Specs prontos ficam em `docs/specs/`. Se eu pedir uma feature que tem spec, ele é a referência.
1. Para features: use `/feature`. Planeje antes de editar e espere minha aprovação.
2. Mudanças pequenas e incrementais; uma coisa por vez; build e testes passando a cada passo.
3. Validação no jogo: **rode você mesmo** o que for mecânico com `tools/autotest.sh` (cubra a feature nova com um
   roteiro em `src/Skywatch.TestDriver`), leia o resultado, o log e os screenshots, e só então me chame. Pode abrir
   e fechar o KSP sem pedir; se ele já estiver aberto, não mexa e me avise. Peça a mim apenas o que não é
   automatizável (cliques reais, arrastar janela, Flight enquanto não houver roteiro, julgamento de visual e
   texto), dizendo **exatamente** o que testar, e atualize `docs/test-checklist.md`.
4. Depois que eu testar algo manualmente, rode `bash tools/lastlog.sh` e analise antes de propor correções.
   Bug sem causa clara → adicione logs primeiro, corrija depois.
5. Decisão de arquitetura relevante → registre em `docs/decisions.md`.
6. Não faça commit sem eu pedir. **Nunca crie branches (nem worktrees): commite sempre direto na `main`.**
   Mensagens de commit: inglês, imperativo, curtas.

## Atribuição e conteúdo público
- **Commits e PRs:** sem trailer `Co-Authored-By`, sem "Generated with…", sem menção a IA na mensagem
  (a atribuição automática também está desligada em `.claude/settings.json`).
- **Tudo que é public-facing** não menciona IA, Claude ou assistentes, nem o uso deles no desenvolvimento:
  README, changelog, release notes, textos e labels do jogo (UI, localização, nomes e descrições de peças,
  contratos), mensagens de log, comentários no código, textos para fórum/SpaceDock/CKAN.
  Escreva como documentação comum de um projeto.
- O objetivo é discrição, não ocultação: nunca negue ou disfarce o uso de IA se eu perguntar ou se for relevante.
- **Exceção:** arquivos do ferramental de desenvolvimento (`CLAUDE.md`, `.claude/`, `docs/development.md`)
  podem falar da IA normalmente.
- **Exceção (traduções):** as traduções que não são `en-us` são feitas com IA e **devem dizer isso** no README, no
  texto de divulgação e num comentário no topo de cada arquivo, convidando falantes nativos a revisar e contribuir.
  Vale só para o aviso sobre as traduções; o resto da regra continua, inclusive nas mensagens de commit.
