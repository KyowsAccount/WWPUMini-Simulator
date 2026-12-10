# HANDOFF — Marcos M0, M1 e M2 Concluídos

## O que está pronto
- **M0:** `WwpuMiniSimulator.sln`, `Wwpu.Core` (`net8.0`, zero Godot), `Wwpu.Tests` (xUnit), projeto Godot 4.7.2 (`godot/`), `SPEC.md`, `DECISOES.md`, `AGENTS.md`, `gpu_commands.json`.
- **M1 (`src/Wwpu.Core/`):** `Isa.cs`, `Alu.cs` (`ComputeNf` com TODO), `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs` (96 testes incl. A7 + B2–B10).
- **M2 (`src/Wwpu.Core/`):**
  - `Assembler.cs`: 2 passos, case-insensitive, `;`, rótulos, `.define` (`dec`/`0x`/`0b`), mapa `AddressToLine`/`LineToAddress`, limite 256 palavras, erros com linha, aviso `STRX`/`LODX` fora da variante `Network`.
  - `Disassembler.cs`: desmontagem palavra/programa com suporte a dicionário de rótulos.
  - `HexLoader.cs`: exportação e carregamento `.hex` (comentários `;`, `0x`, limite 256 palavras).
- **Testes:** `dotnet test` passando **171/171** (`0` erros, `0` avisos).

## Decisões tomadas (ver `docs/DECISOES.md`)
- Godot 4.7.2 .NET (`net8.0`). Hipóteses B1–B10 isoladas em `SimulatorOptions`, `Isa.cs`, `Alu.ComputeNf()` e `godot/gpu_commands.json`.
- `STR`/`LOD` exigem `[m]` (`0..127`/`.define`); `STRX`/`LODX` aceitam 1 ou 2 operandos; `.hex` usa `X4` uma palavra/linha.

## Arquivos principais
- `src/Wwpu.Core/`: `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`
- `tests/Wwpu.Tests/`: `IsaTests.cs`, `AluTests.cs`, `CpuA7Tests.cs`, `CpuEdgeTests.cs`, `AssemblerTests.cs`, `DisassemblerAndHexTests.cs`
- `docs/SPEC.md` | `docs/DECISOES.md` | `AGENTS.md`

## Próximo passo — Marco M2R (Auditoria) ou M3 (Interface base)
- **M2R (Auditoria somente leitura):** revisar `src/Wwpu.Core/` e `tests/Wwpu.Tests/` contra `docs/SPEC.md` e `docs/DECISOES.md` (sem editar código) e gerar `docs/AUDITORIA_M2.md`.
- **M3 (Interface base em `godot/`):** layout escuro PT-BR (controles topo, lâmpadas esq., painéis centro, `CodeEdit` dir., trace baixo), texturas 16×16 (`lamp_off.png`/`lamp_on.png` em `_Draw()` com escalas `1×1`/`2×2` e zoom 8..32), controles (Run/Pause, Step, Reset, Montar+Carregar, slider 0,14–2000 Hz, drag-drop) e `user://settings.cfg`.
