---
name: lastlog
description: Analisar o log da última sessão do KSP e diagnosticar problemas
argument-hint: "[--full] [o que eu estava testando]"
allowed-tools: Bash(bash tools/lastlog.sh:*), Read, Grep, Glob
---

Acabei de testar no KSP de desenvolvimento. Contexto do teste (pode estar vazio): $ARGUMENTS

1. Rode `bash tools/lastlog.sh` (adicione `--full` se eu pedi ou se não houver exceções do Skywatch mas houver
   exceções estranhas). Confira pelas datas que os logs são da sessão que acabou de acontecer.
2. Resuma em português: o mod carregou? (procure "Skywatch ... loaded"), self-tests (`[SELFTEST]` PASS/FAIL,
   e quais checagens esperadas não rodaram), warnings/erros do Skywatch, exceções.
3. Para cada problema: causa provável com `arquivo:linha` do nosso código, e grau de confiança.
   Se a causa não estiver clara, proponha **logs a adicionar** em vez de um "fix" no escuro.
4. Proponha as correções, mas **não edite nada** até eu confirmar.
