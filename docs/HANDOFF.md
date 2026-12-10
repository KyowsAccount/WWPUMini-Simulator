# HANDOFF — Marco M0 Concluído

## O que está pronto
- Estrutura base criada: `WwpuMiniSimulator.sln`, `src/Wwpu.Core`, `tests/Wwpu.Tests`, `godot/`, `docs/`, `examples/`.
- Documentação normativa: `AGENTS.md` (≤60 linhas), `docs/SPEC.md` (≤250 linhas), `docs/DECISOES.md`, `docs/PROMPT_MESTRE.md`, `docs/WWPU_Mini_Technical_Report.md` e `README.md`.
- `Wwpu.Core` (`net8.0`, `Nullable=enable`, zero Godot) com `CpuVariant`, `IndirectAddressMode` e `SimulatorOptions`.
- Projeto Godot 4.7.2 .NET (`godot/Wwpu.Godot.csproj`, `godot/project.godot`, `Main.tscn`, `Main.cs`, `gpu_commands.json`) compilando junto na solução.
- `Wwpu.Tests` (xUnit) validando `SimulatorOptions` com build e testes passando.

## Decisões tomadas (ver `docs/DECISOES.md`)
- Godot alvo fixado em **4.7.2 .NET** (`net8.0` via `global.json`).
- Todos os pontos em aberto do Apêndice B (`B1`–`B10`) e Anexo A estão documentados e isolados em `SimulatorOptions` e `godot/gpu_commands.json`.

## Arquivos principais
- `WwpuMiniSimulator.sln` | `global.json` | `.gitignore` | `.editorconfig`
- `src/Wwpu.Core/CpuVariant.cs` | `src/Wwpu.Core/SimulatorOptions.cs`
- `tests/Wwpu.Tests/SimulatorOptionsTests.cs`
- `godot/Wwpu.Godot.csproj` | `godot/project.godot` | `godot/gpu_commands.json`
- `docs/SPEC.md` | `docs/DECISOES.md` | `AGENTS.md`

## Próximo passo — Marco M1 (Núcleo) — PLANO JÁ APROVADO PELO USUÁRIO
1. `Isa.cs`: enum `Opcode` (`00000..10110`), layout de bits do SPEC §5, `Encode*`/`Decode` → `DecodedInstruction` (record).
2. `Alu.cs`: `Compute(op, a, b)` → `q` 9 bits, `r`, flags; `SUB/SUI` borrow; `NAND/NOR/XNOR` 8 bits; `ComputeNf()` com `TODO`.
3. `CpuFlags.cs` (OF/ZF/PF/NF + complementos) e `CfgMode.cs` (7 modos, bit 7 reservado).
4. `StepTrace.cs`: records imutáveis (`RamAccess`, `PortAccess`, `Warnings`; `GpuEvent` placeholder até M5).
5. `WwpuCpu.cs`: estado (PM, RAM, R0–R7, IN/OUT, flags, CFG, PC, halt, contadores), `Reset()`, `LoadProgram()`, `Step()`, snapshot; hipóteses via `SimulatorOptions`; `STRX/LODX` só em Network.
6. Testes: `IsaTests.cs`, `AluTests.cs`, `CpuA7Tests.cs` (15 casos A7), `CpuEdgeTests.cs` (bordas B2–B10).
7. Pronto quando `dotnet test` passar 100%; atualizar HANDOFF, commit + push.
