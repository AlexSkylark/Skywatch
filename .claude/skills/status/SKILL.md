---
name: status
description: Dizer em que ponto do roadmap o desenvolvimento está, qual é o próximo passo e gerar o prompt para começá-lo
argument-hint: "[foco opcional, ex.: \"só a v0.01\"]"
allowed-tools: Bash(git status:*), Bash(git log:*), Bash(git diff:*), Bash(dotnet test:*), Read, Grep, Glob
disable-model-invocation: true
---

Quero saber onde estamos e o que fazer a seguir. Foco (pode estar vazio): $ARGUMENTS

Isto é só leitura: **não edite nenhum arquivo** e não faça commit.

1. **Leia o estado do zero**, sem confiar em nada de sessões anteriores:
   - `docs/roadmap.md` (fases, versões, regras decididas) e a "Fase atual" do `CLAUDE.md`;
   - `docs/specs/` (quais specs existem), `docs/test-checklist.md` (o que tem passos de teste e o que está
     marcado como pendente) e `docs/decisions.md`;
   - `git status` (mudanças não commitadas, branch) e `git log --oneline -20`;
   - `dotnet test tests/Skywatch.Core.Tests` para confirmar que o Core está verde.
2. **Onde estamos** (curto, em português): fase e versão atuais; o que da versão atual já está feito
   (com a evidência: commit, spec, teste, seção do checklist) e o que falta. Aponte inconsistências, por
   exemplo: a "Fase atual" do `CLAUDE.md` não bate com o roadmap, um spec sem implementação, código sem spec,
   uma seção do checklist que ainda diz "added when…", testes falhando, mudanças não commitadas.
3. **Próximo passo:** um só, o mais natural pelo roadmap. Diga por que é ele. Se houver duas opções
   razoáveis, cite a outra em uma linha.
4. **Prompt para começar**, num bloco de código pronto para colar:
   - se o próximo passo precisa de design ou de spec, o prompt de abertura de uma conversa nova no Project
     do claude.ai, começando pelo tipo ("Design: …", "Spec: …", "Revisão: …" ou "Pesquisa: …"), dizendo o
     objetivo e o que a conversa deve produzir, e citando os arquivos de `docs/` relevantes;
   - se já existe um spec pronto e não implementado, o comando `/feature docs/specs/<arquivo>.md`;
   - se há mudanças não commitadas que deveriam ser fechadas antes, diga isso primeiro e sugira a mensagem
     de commit (inglês, imperativa, curta, sem menção a IA).
