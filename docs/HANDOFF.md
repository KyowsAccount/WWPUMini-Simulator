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

## Próximo passo — Marco M1 (Núcleo)
Implementar em `src/Wwpu.Core/` e testar em `tests/Wwpu.Tests/`:
1. `Isa.cs`: opcodes `00000..10110`, codificação/decodificação de 16 bits (`B1`) e metadados dos campos.
2. `Alu.cs`: 10 operações ALU (aritmética mod 256, `q` de 9 bits, `SUB/SUI` borrow, `NAND/NOR/XNOR` 8 bits, `ComputeNf()` isolado com `TODO`).
3. `CpuFlags.cs` e `CfgRegister.cs`: `OF/!OF/ZF/!ZF/PF/NF`, 7 modos `CFG` (bit 7 reservado) e interações (`RomMode + RCWCRAM`, `SafeMode` pré-saturação, `ZeroReg`, `FlagsLock`, `IgnoreJMPs`).
4. `CpuState.cs`, `StepTrace.cs` (imutável) e `WwpuCpu.cs` (`Reset()`, `Step()`, PM 256×16, RAM 128×8, `R0..R7`, `IN 1..5`, `OUT 1..6`, variantes `Normal`/`Gpu`/`Network` base).
5. Bateria completa dos **15 testes obrigatórios do Anexo A7** em `Wwpu.Tests` (+ bordas de `B2`–`B10`).
