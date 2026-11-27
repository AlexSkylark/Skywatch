---
paths:
  - "src/**/*.cs"
---

# Runtime do KSP (Mono, .NET Framework 4.x)

Todo código em `src/` roda no Mono do Unity 2019.4:
- Sem default interface methods; `record`/`init` exigem polyfill (não temos).
- Evite APIs só de .NET Core (Span, `HashCode`, `string.Contains(char)` etc.).
- O target net472 do Core pega a maioria desses erros na compilação; a camada KSP só pega no build do plugin.
- `LangVersion` é fixo em `12` (C# 12): não use sintaxe de versões mais novas. Sintaxe do C# 12 é ok,
  desde que não dependa de runtime/BCL novos.
