# HANDOFF — M0 a M5 Concluídos

## O que está pronto
- **M0–M2R (`src/Wwpu.Core/`, `tests/Wwpu.Tests/`):** núcleo determinístico (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`), `AUDITORIA_M2.md`.
- **M3–M4 (`godot/`, `scripts/`):** tema escuro PT-BR, lâmpadas `_Draw()` (`1×1`/`2×2`, zoom `8..32`, texturas 16×16 overrideable, grade/bloom), `CodeEdit`, controles completos (`Espaço`, `F10`, `Ctrl+R`, `F5`/`Ctrl+S`, slider `0,14..2000 Hz`, drag-drop, `Teclado → IN 2`), inspetor completo (6 abas + base global + `Estado completo` + `Datapath`), `TraceBottomPanel` 1000 linhas + CSV.
- **M5 (`src/Wwpu.Core/Gpu4Bagp.cs`, `StepTrace.cs`, `WwpuCpu.cs`, UI):**
  - 4BAGP (`16×16` tela e buffer separados), `GpuCommandTable` carregada de `godot/gpu_commands.json` (fallback `1..14`), gatilho síncrono em `OUT 6` só na variante `Gpu`.
  - Implementados `PND`, `DRW` (Bresenham), `MBS`, `CSC`, `CSB`, `CEV`, `PXD` → `IN 1`, mais stubs documentados (`CHR/NMB/MBC/CCH/CCB/CNB/NMD`) com aviso no trace e exibição nos painéis/stubs.
- **Testes:** `dotnet test` passando **187/187** (`Gpu4BagpTests.cs` + suíte anterior).

## Decisões tomadas (ver `docs/DECISOES.md` §21–23)
- `Wwpu.Core` segue 100% livre de Godot; `OUT 6` fora de `CpuVariant.Gpu` não aciona a GPU.

## Arquivos principais (M5)
- `src/Wwpu.Core/Gpu4Bagp.cs` | `src/Wwpu.Core/StepTrace.cs` | `src/Wwpu.Core/WwpuCpu.cs`
- `tests/Wwpu.Tests/Gpu4BagpTests.cs`
- `godot/Scripts/`: `SimulatorHost.cs`, `LampPanel.cs`, `PortsPeripheralsTab.cs`, `FullStateTab.cs`, `DatapathPanel.cs`, `Main.cs`

## Próximo passo — Marco M6 (Network opcional) ou M7 (Acabamento)
1. **M6 (opcional):** expor na UI a opção `IndirectMode` (`Port6` / `Register`), switch virtual de rede simples acoplado às portas/RAM na variante `Network` (sem inventar protocolo não documentado, registrando em `DECISOES.md`) e testes de `STRX`/`LODX` + switch.
2. **M7 (Acabamento):** programas em `examples/` (contador, soma com overflow, loop `BRC`, `CFG`, portas e demo GPU), `README.md` final e configuração/instruções de exportação desktop.
