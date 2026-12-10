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

## M1 (Núcleo) — CONCLUÍDO
- `src/Wwpu.Core`: `Isa.cs` (opcodes, `Encode*`/`Decode`, layout B1), `Alu.cs` (`Compute`, `ComputeFlags`, `ComputeNf` TODO), `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs` (records imutáveis + `CpuSnapshot`), `WwpuCpu.cs` (`Reset`, `LoadProgram`, `Step`, `Snapshot`, `SetInput/SetCfg/WriteRam/SetRegister` p/ UI).
- Testes: 96 passando (`IsaTests`, `AluTests`, `CpuA7Tests` = 15 casos A7, `CpuEdgeTests` = B2–B10 + trace). Helper `tests/Wwpu.Tests/T.cs` monta programas sem assembler.
- Decisões novas (DECISOES.md §5–11): HLT mantém PC; Reset preserva PM; R0Latch em toda escrita; GPU só reservada.
- Ainda não existe: assembler/desmontador/`.hex` (M2), GPU (M5), switch de rede (M6).

## Próximo passo — Marco M2 (Assembler)
1. `Assembler.cs` em `Wwpu.Core`: sintaxe do SPEC §5 (case-insensitive, `;`, rótulos, dec/0x/0b, `.define`, `[m]` p/ RAM, `CFG Modo, 0|1`, condições `OF NOF ZF NZF PF NF`); erros com nº de linha; aviso >256 palavras; mapa endereço↔linha; usar `Isa.Encode*`.
2. `Disassembler.cs` (palavra → texto) e `HexLoader.cs` (exportar/importar lista hex, uma palavra por linha).
3. Testes de montagem/roundtrip em `tests/Wwpu.Tests` (incluir o programa do A7 caso 15 montado de texto).
