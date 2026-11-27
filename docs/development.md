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

## Comandos do Claude Code neste projeto
| Comando | Para quê |
|---|---|
| `/feature <descrição>` | Planejar → (você aprova) → implementar Core + testes → camada KSP → roteiro de teste |
| `/lastlog [contexto]` | Depois de testar no jogo: a IA lê o log (`tools/lastlog.sh`) e diagnostica, sem editar nada |
| `/api <pergunta>` | Pergunta sobre a API do KSP respondida com o código decompilado real |
| `/review` | Revisão independente das mudanças não commitadas (subagente `code-reviewer`) |
| `/ingame-test` | Gera o roteiro de teste in-game e adiciona em `docs/test-checklist.md` |

Subagentes (`.claude/agents/`): `code-reviewer` e `ksp-api-researcher`.

Automático: um **hook** (`.claude/hooks/post-edit.sh`) compila a solução depois de cada edição da IA em
`.cs`/`.csproj` e devolve os erros de compilação para ela corrigir na hora.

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
- **Project → repo:** quando o Alex confirma uma decisão numa conversa do Project, ela é commitada e enviada
  **direto para a `main`**, sem PR. Isso vale só para arquivos em `docs/`. Mudanças em código, `CLAUDE.md`
  ou `.claude/` feitas a partir do Project continuam indo por branch com PR.
  Não deixe decisão só na conversa: se não está no repo, o Claude Code no Rider não sabe dela.
- **No Rider:** como a `main` recebe commits de fora, rode `git pull` antes de começar uma sessão
  do Claude Code.

## Problemas comuns
- **O hook não roda no Windows:** confira se o Git for Windows está instalado (o Claude Code usa o Git Bash)
  e rode `/hooks` no Claude Code para ver se ele foi carregado.
