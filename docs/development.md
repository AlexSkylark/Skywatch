# Desenvolvimento com Claude Code

Este arquivo descreve o ferramental de IA usado no desenvolvimento do Skywatch. As regras que a IA segue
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

`/feature`, `/review` e `/ingame-test` só rodam quando você chama. `/api` e `/lastlog` a IA também pode
usar sozinha quando fizer sentido.

Subagentes (`.claude/agents/`): `code-reviewer` e `ksp-api-researcher`.

## Instruções em camadas
- `CLAUDE.md`: o que vale sempre (fase, ambiente, comandos, arquitetura, restrições, fluxo, atribuição).
- `.claude/rules/ksp-layer.md`: armadilhas de KSP/Unity, DevWindow, self-tests. Só carrega quando a IA
  mexe em `src/Skywatch/**`.
- `.claude/rules/mono-runtime.md`: limites do runtime Mono. Só carrega para `src/**/*.cs`.

Se a IA ignorar uma regra, o primeiro suspeito é o `CLAUDE.md` ter crescido demais: mova o que é de uma
área só para uma rule.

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

## Roadmap
`docs/roadmap.md` é a **única fonte de verdade** do roadmap. Mudanças de design entram por commit neste repo.

O Project do claude.ai "Skywatch mod for KSP" (onde as discussões de design acontecem) lê o repo pela
integração do GitHub: `docs/` e `CLAUDE.md` estão adicionados ao conhecimento do Project. Não existe mais
cópia do roadmap no Project, então nada precisa ser sincronizado à mão.

- **Repo → Project:** o Project sincroniza `docs/` e `CLAUDE.md` da `main`. Se uma conversa de design
  parecer desatualizada, clique em **Sync now** no repositório, no painel de conhecimento do Project.
- **Project → repo:** tudo que sai de uma conversa do Project é aprovado pelo Alex na própria conversa e
  então commitado e enviado **direto para a `main`**, sem PR (aprovar duas vezes não acrescenta nada).
  O Project cuida de design (`docs/`) e do ferramental (`CLAUDE.md`, `.claude/`, `tools/`, CI, build);
  código do mod continua sendo feito no Rider.
  Não deixe decisão só na conversa: se não está no repo, o Claude Code no Rider não sabe dela.
- **No Rider:** como a `main` recebe commits de fora, rode `git pull` antes de começar uma sessão
  do Claude Code.

## Problemas comuns
- **O hook não roda no Windows:** confira se o Git for Windows está instalado (o Claude Code usa o Git Bash)
  e rode `/hooks` no Claude Code para ver se ele foi carregado.
- **O hook de Stop demora:** ele só roda testes quando Core/testes mudaram e ainda não passaram nesse estado.
  Se mesmo assim incomodar numa sessão exploratória, peça para a IA commitar ou descartar as mudanças do Core.
- **`DotnetToolSettings.xml` não encontrado ao instalar o csharp-ls:** falta o .NET 10 SDK (ver acima).
- **Plugin `csharp-lsp` sem diagnósticos:** rode `/plugin` e veja a aba **Errors**; `Executable not found`
  significa que falta o `csharp-ls` no PATH.
