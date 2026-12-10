# HANDOFF — M0 a M5 e M7 Concluídos (Pronto para M8)

## O que está pronto
- **M0–M2R:** solução `.sln`, `SPEC.md`, `DECISOES.md`, `AGENTS.md`, núcleo `Wwpu.Core` (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`), auditoria `AUDITORIA_M2.md` (baixas D1–D4 e D5a corrigidas no M7).
- **M3–M5 (`godot/`, `scripts/`):** interface Godot 4.7.2 .NET completa PT-BR — grade de lâmpadas `_Draw()` (`1×1`/`2×2`, zoom `8..32`, `lamp_off.png`/`lamp_on.png`), inspetor completo (6 abas + base global + `Estado completo` + `Datapath` Figura 1), trace 1000 linhas + CSV, e GPU 4BAGP (`gpu_commands.json`, `PND`, `DRW` Bresenham, `MBS`, `CSC`, `CSB`, `CEV`, `PXD` → `IN 1`, stubs).
- **M7 (`examples/`, `README.md`, `scripts/`):** 7 programas de exemplo (`01_contador`..`07_network_indireto`), seletor `IndirectMode` na aba Rede, `README.md` final, `godot/export_presets.cfg.example` e `scripts/export_desktop.sh`. M6 (switch virtual opcional) omitido por opção de escopo.
- **Testes:** `dotnet test` passando **195/195** (`ExamplesTests` executa todos os 7 exemplos + regressões D1–D3).

## Decisões tomadas (ver `docs/DECISOES.md` §1–25)
- `Wwpu.Core` 100% puro e livre de Godot; todas as hipóteses do Apêndice B isoladas em `SimulatorOptions`, `Isa.cs`, `Alu.ComputeNf()` (`TODO`) e `godot/gpu_commands.json`.

## Arquivos principais
- `src/Wwpu.Core/`: `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`, `Gpu4Bagp.cs`, `SimulatorOptions.cs`, `CpuVariant.cs`
- `examples/`: `01_contador.asm` .. `07_network_indireto.asm`
- `godot/`: `project.godot`, `gpu_commands.json`, `export_presets.cfg.example`, `textures/`, `Scripts/*.cs`

## Próximo passo — Marco M8 (Auditoria Final somente leitura)
1. Revisão **somente leitura** (sem editar código `.cs`/`.tscn`) comparando todo o repositório contra `docs/PROMPT_MESTRE.md` (seção 3, seção 6 critério de pronto, Anexo A e tabela A7) e `docs/SPEC.md` / `docs/DECISOES.md`.
2. Produzir `docs/AUDITORIA_FINAL.md` registrando conformidade item a item, evidência dos testes (`195/195`) e confirmando ausência de divergências críticas abertas.
