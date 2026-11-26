# Skywatch — instruções para a IA

Skywatch é um mod para **Kerbal Space Program 1.12.5**: sucessor espiritual do ResearchBodies
(corpos celestes escondidos e descoberta progressiva), depois expandido com um loop de "Deep Sky".
Design completo e fases em `docs/roadmap.md`. **Leia o roadmap antes de propor qualquer feature.**

Converse comigo (Alex) em **português**. Código, comentários, nomes, logs e mensagens de commit em **inglês**.

## Fase atual
**Phase 1 → v0.01 "First Light"**: estado de descoberta por corpo + persistência no save,
esconder corpos conforme o estado (tracking station, map view, voo), UI inicial do Observatório.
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
- Um hook já compila a solução depois de cada edição em `.cs`/`.csproj`. Se ele reportar erro, corrija antes de seguir.

## Arquitetura
```
src/Skywatch.Core/   lógica pura — SEM referências a KSP/UnityEngine. Compila em net472 e net8.0.
src/Skywatch/        camada KSP fina: ScenarioModule, KSPAddon, PartModules, patches Harmony, UI.
                     Compila os fontes do Core dentro dele → o mod é UM único Skywatch.dll.
tests/               xUnit, só para o Core.
GameData/Skywatch/   o que o jogador instala. Plugins/ é gerado pelo build (não versionado).
tools/               scripts (lastlog, setup). Hooks e setup do Claude Code ficam em .claude/.
docs/                roadmap, checklist de testes in-game, decisões.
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

## Armadilhas de KSP/Unity/Mono
- **Null do Unity:** para `UnityEngine.Object` (MonoBehaviour, GameObject, Part, CelestialBody…) use
  `== null` / `!= null`. **Nunca** `?.`, `??` ou `is null` — eles ignoram o null sobrecarregado do Unity.
- **Runtime antigo:** sem default interface methods; `record`/`init` exigem polyfill (não temos);
  evite APIs só de .NET Core (Span, `HashCode`, `string.Contains(char)` etc.). O target net472 do Core pega a maioria.
- **GameEvents:** todo `GameEvents.X.Add(handler)` precisa de `Remove` correspondente em `OnDestroy`.
- **Desempenho:** nada de alocação/LINQ em `Update`, `FixedUpdate` ou `OnGUI` que rodam todo frame.
- **Persistência:** só via `SkywatchScenario` (`OnSave`/`OnLoad`). Dados corrompidos geram warning, nunca exceção.
- **Exceções:** callbacks do KSP (OnLoad, eventos, patches) devem ter try/catch com `Log.Exception` —
  uma exceção não tratada pode quebrar o save do jogador.
- **Harmony:** um arquivo por método alvo em `src/Skywatch/Patches/`, com comentário dizendo o que o patch
  muda e por quê. Prefira Postfix a Prefix; Prefix que retorna false só com justificativa.
- **Logs:** sempre pela classe `Log` (prefixo `[Skywatch]`). `Log.Debug` para detalhes de desenvolvimento.

## Ferramentas de dev no jogo
- `DevWindow` (só em Debug, Ctrl+Alt+W): força estados de descoberta. Quando uma feature precisar de
  atalho para teste, adicione um botão lá.
- Saves de teste no KSP de dev: `sw-sandbox`, `sw-career-early`, `sw-career-late`.

## Fluxo de trabalho
1. Para features: use `/feature`. Planeje antes de editar e espere minha aprovação.
2. Mudanças pequenas e incrementais; uma coisa por vez; build e testes passando a cada passo.
3. Ao terminar algo que só dá para validar no jogo, diga **exatamente** o que eu devo testar
   (cena, passos, o que esperar no log) e atualize `docs/test-checklist.md`.
4. Depois que eu testar, rode `bash tools/lastlog.sh` e analise antes de propor correções.
   Bug sem causa clara → adicione logs primeiro, corrija depois.
5. Decisão de arquitetura relevante → registre em `docs/decisions.md`.
6. Não faça commit sem eu pedir. Mensagens de commit: inglês, imperativo, curtas.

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
