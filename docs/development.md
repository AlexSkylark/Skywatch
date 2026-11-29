# Desenvolvimento com Claude Code

Este arquivo descreve o ferramental de IA usado no desenvolvimento do Skywatch e é a fonte única das
regras do espaço de design. As regras que a IA segue
estão em [`CLAUDE.md`](../CLAUDE.md); a configuração (permissões, hook, comandos, subagentes) em `.claude/`.
O README e o restante da documentação pública não falam disso — ver a seção "Atribuição e conteúdo público"
do `CLAUDE.md`.

## Ambiente na máquina do Alex
Pré-requisito: o ambiente das Fases 1–7 do guia (KSP de dev em `D:\KSP\KSP-Dev`, `KSP_ROOT` definido,
Rider, Claude Code, referência em `D:\KSP\ksp-reference`).

1. Repositório em `E:\Projetos\ksp-mods\Skywatch`.
2. Setup geral (junction do GameData + git), na raiz do repositório:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\setup.ps1
   ```
3. Configuração local do Claude Code (libera a pasta de referência em `.claude\settings.local.json`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .claude\setup-local.ps1
   ```
4. Primeiro build e testes — ver o README.

## Skills do Claude Code neste projeto
Ficam em `.claude/skills/<nome>/SKILL.md` e são chamadas com `/<nome>`.

| Skill | Para quê |
|---|---|
| `/feature <descrição ou docs/specs/...>` | Planejar → (você aprova) → implementar Core + testes → camada KSP → roteiro de teste. Com um spec, confere cada critério de aceite |
| `/lastlog [contexto]` | Depois de testar no jogo: a IA lê o log (`tools/lastlog.sh`, inclusive os `[SELFTEST]`) e diagnostica, sem editar nada |
| `/api <pergunta>` | Pergunta sobre a API do KSP respondida com o código decompilado real |
| `/review` | Revisão independente das mudanças não commitadas (subagente `code-reviewer`) |
| `/ingame-test` | Gera o roteiro de teste in-game e adiciona em `docs/test-checklist.md` |
| `/status [foco]` | Onde estamos no roadmap, próximo passo e o prompt pronto para começá-lo (conversa no Project ou `/feature`). Só leitura |

`/feature`, `/review`, `/ingame-test` e `/status` só rodam quando você chama. `/api` e `/lastlog` a IA também pode
usar sozinha quando fizer sentido.

Subagentes (`.claude/agents/`): `code-reviewer` e `ksp-api-researcher`.

## Onde cada regra mora
Cada regra fica em um lugar só; os outros apontam para ele.
- `CLAUDE.md`: o que o Claude Code no Rider precisa sempre (fase, ambiente, comandos, arquitetura,
  restrições de design, fluxo de implementação, atribuição).
- `.claude/rules/ksp-layer.md`: armadilhas de KSP/Unity, DevWindow, self-tests. Só carrega quando a IA
  mexe em `src/Skywatch/**`.
- `.claude/rules/mono-runtime.md`: limites do runtime Mono. Só carrega para `src/**/*.cs`.

- Este arquivo: ambiente, ferramental e as regras do espaço de design (seção abaixo).
- Instruções do Project no claude.ai: só um ponteiro para este arquivo.

Se a IA ignorar uma regra, o primeiro suspeito é o `CLAUDE.md` ter crescido demais: mova o que é de uma
área só para uma rule. De vez em quando, rode `/doctor` no Claude Code para auditar as instruções.

## Verificação automática
- **Hook pós-edição** (`.claude/hooks/post-edit.sh`): compila a solução depois de cada edição da IA em
  `.cs`/`.csproj` e devolve os erros para ela corrigir na hora.
- **Hook de Stop** (`.claude/hooks/stop-tests.sh`): antes da IA encerrar um turno, roda os testes do Core se
  `src/Skywatch.Core` ou `tests/` mudaram. Se falharem, a IA continua trabalhando até passarem. Guarda o último
  estado verde em `.git/skywatch-last-green-tests`, para não repetir testes quando nada mudou.
- **Self-tests in-game** (`[SELFTEST]`, só em Debug): checagens somente-leitura que escrevem PASS/FAIL no log,
  resumidas pelo `tools/lastlog.sh`. Formato e lista em `docs/specs/v0.01-debug-selftests.md`.
- **Code intelligence (C#)**: o plugin `csharp-lsp` está habilitado em `.claude/settings.json`; ele dá à IA
  diagnósticos e navegação por símbolo. Precisa do servidor de linguagem instalado uma vez:
  `dotnet tool install --global csharp-ls`. As versões atuais do csharp-ls exigem o **.NET 10 SDK**
  (`winget install Microsoft.DotNet.SDK.10`, convive com o SDK 8); só com o SDK 8, use `--version 0.20.0`.
  Opcional: o hook de build já pega erros de compilação. Se o Claude Code não instalar o plugin sozinho, rode
  `/plugin install csharp-lsp@claude-plugins-official`.
- **CI** (GitHub Actions): compila o Core e roda os testes a cada push e PR.

## Fluxo
O fluxo de trabalho (planejar → aprovar → implementar em passos pequenos → teste in-game → `/lastlog`)
está descrito no `CLAUDE.md`, seção "Fluxo de trabalho".

## Espaço de design (Project do claude.ai)
Esta seção é a **fonte única** das regras de trabalho no Project "Skywatch mod for KSP". As instruções do
Project só apontam para cá; para mudar o fluxo, mude este arquivo.

**Papel:** design, specs, revisão e ferramental. Código do mod nunca é escrito no Project, e o Project não
afirma detalhes da API do KSP: isso é feito no Rider, onde está o código decompilado.

**Antes de propor qualquer coisa:** ler `docs/roadmap.md` e `docs/decisions.md`. O High Concept é o único
documento que fica só no Project.

**Sincronização:**
- `docs/roadmap.md` é a única fonte de verdade do roadmap; não existe cópia no Project.
- **Repo → Project:** no início de cada conversa, a IA lê `docs/` e `CLAUDE.md` direto do disco
  (`E:\Projetos\ksp-mods\Skywatch`), pelo computador conectado ao claude.ai (app do Claude aberto no PC). Assim
  ela vê o mesmo texto que o Claude Code no Rider, inclusive mudanças ainda não commitadas.
  Só se o computador não estiver acessível, ela usa a cópia que o Project guarda da `main` pela integração do
  GitHub, e avisa que pode estar desatualizada. Essa cópia só atualiza com **Sync now** no repositório, no painel
  de conhecimento do Project (não há sync automático).
- **Project → repo:** no fim de cada conversa, a IA lista o que muda no repo e mostra o texto. Depois que o
  Alex aprova na conversa, ela grava os arquivos **direto no disco** do repo local, sem PR (aprovar duas vezes
  não acrescenta nada). Vale para `docs/` (roadmap, decisions, specs, test-checklist), `CLAUDE.md`,
  `tools/`, CI e build. O acesso remoto não grava em `.claude/`: mudanças ali a IA do Project entrega como
  prompt para o Claude Code. Como o Claude Code no Rider lê o mesmo disco, ele já vê a
  mudança na hora, antes de qualquer commit.
  Não deixe decisão só na conversa: se não está no repo, o Claude Code no Rider não sabe dela.
- **Commit:** a IA do Project não roda `git`. O Alex (ou o Claude Code, quando ele pedir) commita e dá push.
  Depois do push, o **Sync now** só importa para a cópia de reserva do Project.
- **Pedidos ao Claude Code:** sempre que algo precisar ser feito no Rider (commit, implementação, pesquisa
  na API, teste), a IA do Project entrega o prompt pronto num bloco de código, para o Alex colar no Claude Code.

**Commits de mudanças vindas do Project:** a IA sugere a mensagem junto com o texto aprovado; mensagens em
inglês, imperativas, curtas; sem nenhuma menção a IA (ver "Atribuição e conteúdo público" no `CLAUDE.md`).

**Specs** (`docs/specs/<versão>-<feature>.md`): objetivo, regras, casos-limite, pesquisa necessária no Rider,
critérios de aceite, fora de escopo e como testar no jogo. São a entrada do `/feature` no Rider.

**Tipos de conversa:** para saber qual conversa abrir, rode `/status` no Rider. Uma conversa por assunto. Design (resulta em roadmap/decisions), spec (resulta em
`docs/specs/`), revisão (a IA lê os commits no GitHub) e pesquisa (só vira arquivo se virar decisão).

## Problemas comuns
- **O hook não roda no Windows:** confira se o Git for Windows está instalado (o Claude Code usa o Git Bash)
  e rode `/hooks` no Claude Code para ver se ele foi carregado.
- **O hook de Stop demora:** ele só roda testes quando Core/testes mudaram e ainda não passaram nesse estado.
  Se mesmo assim incomodar numa sessão exploratória, peça para a IA commitar ou descartar as mudanças do Core.
- **`DotnetToolSettings.xml` não encontrado ao instalar o csharp-ls:** falta o .NET 10 SDK (ver acima).
- **Plugin `csharp-lsp` sem diagnósticos:** rode `/plugin` e veja a aba **Errors**; `Executable not found`
  significa que falta o `csharp-ls` no PATH.

## Conferir o debugger do Rider
Na configuração do ambiente (não é teste de release): no menu principal do KSP-Dev, anexe o Rider
(Run → Attach to Unity Process → WindowsPlayer), carregue um save e confira que um breakpoint em
`SkywatchScenario.OnLoad` é atingido. `Bootstrap.Awake` roda na tela de carregamento, cedo demais para anexar.
