# HANDOFF — M0 a M7 Concluídos (Pronto para M8)

## O que está pronto
- **M0–M2R:** solução `.sln`, `SPEC.md`, `DECISOES.md`, `AGENTS.md`, núcleo `Wwpu.Core` (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`), auditoria `AUDITORIA_M2.md` (baixas D1–D4 e D5a corrigidas).
- **M3–M5 (`godot/`, `scripts/`):** interface Godot 4.7.2 .NET completa PT-BR — grade de lâmpadas `_Draw()` (`1×1`/`2×2`, zoom `8..32`, `lamp_off.png`/`lamp_on.png`), inspetor completo (6 abas + base global + `Estado completo` + `Datapath` Figura 1), trace 1000 linhas + CSV, e GPU 4BAGP (`gpu_commands.json`, `PND`, `DRW` Bresenham, `MBS`, `CSC`, `CSB`, `CEV`, `PXD` → `IN 1`, stubs).
- **M6 (`src/Wwpu.Core/VirtualNetworkSwitch.cs` + UI):** switch virtual fora de `WwpuCpu` (`OUT 1=TX`, `OUT 2=dest`, `IN 1=RX`, `IN 2=status`, preservando `OUT 6` para `STRX`/`LODX`), loopback, eco automático do Nó 1, injeção de pacote, log e seletor `IndirectMode`.
- **M7 (`examples/`, `README.md`, `scripts/`):** 8 programas de exemplo (`01_contador`..`08_network_switch_loopback`), `README.md` final, `godot/export_presets.cfg.example` e `scripts/export_desktop.sh`.
- **Testes:** `dotnet test` passando **202/202** (`VirtualNetworkSwitchTests`, `ExamplesTests`, `Gpu4BagpTests`, A7, assembler/hex).

## Decisões tomadas (ver `docs/DECISOES.md` §1–25)
- `Wwpu.Core` 100% puro e livre de Godot; `VirtualNetworkSwitch` acoplado externamente a `WwpuCpu` via `StepTrace`/`SetInput`.

## Arquivos principais
- `src/Wwpu.Core/`: `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`, `Gpu4Bagp.cs`, `VirtualNetworkSwitch.cs`, `SimulatorOptions.cs`, `CpuVariant.cs`
- `examples/`: `01_contador.asm` .. `08_network_switch_loopback.asm`
- `godot/`: `project.godot`, `gpu_commands.json`, `export_presets.cfg.example`, `textures/`, `Scripts/*.cs`

## Próximo passo — Marco M8 (Auditoria Final somente leitura)
1. Revisão **somente leitura** (sem editar código `.cs`/`.tscn`) comparando todo o repositório contra `docs/PROMPT_MESTRE.md` (seção 3, seção 6 critério de pronto, Anexo A e tabela A7) e `docs/SPEC.md` / `docs/DECISOES.md`.
2. Produzir `docs/AUDITORIA_FINAL.md` registrando conformidade item a item, evidência dos testes (`202/202`) e confirmando ausência de divergências críticas abertas.
