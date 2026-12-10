# HANDOFF — M0, M1, M2, M2R, M3 e M4 Concluídos

## O que está pronto
- **M0–M2R (`src/Wwpu.Core/`, `tests/Wwpu.Tests/`):** núcleo determinístico (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`), `AUDITORIA_M2.md`, **171/171** testes passando.
- **M3 (`godot/`, `scripts/`):** layout escuro PT-BR monoespaçado, grade de lâmpadas `_Draw()` (`1×1`/`2×2`, zoom `8..32`, texturas 16×16 overrideable, grade/bloom), `CodeEdit`, controles (`Espaço`, `F10`, `Ctrl+R`, `F5`/`Ctrl+S`, slider log `0,14..2000 Hz`, drag-drop `.asm`/`.hex`, `Teclado → IN 2`), `user://settings.cfg`.
- **M4 (`godot/Scripts/`):**
  - Seletor global de base (`Decimal`, `Hexadecimal`, `Binário`, `Com sinal`) persistido em `settings.cfg`.
  - 6 abas centrais: `CpuRegsInspectorTab` (palavra 16b colorida, LEDs de flags + `FlagsLock` + `q` 9b, `R0..R7` com `Ra/Rb/Rd`, `CFG` bancada), `RamInspectorTab` (16×8 hex+ASCII, busca, edição duplo clique), `ProgramMemoryTab` (256 end., breakpoints por clique, sync bidirecional endereço↔linha), `PortsPeripheralsTab` (`IN 1–5` num+8 chaves, `OUT 1–6`+histórico, GPU/Rede), `FullStateTab` (tabela unificada + copiar TSV), `DatapathPanel` (Figura 1 conceitual em `_Draw()` com destaque e barramentos).
  - `TraceBottomPanel`: tabela circular de 1000 linhas com exportação CSV.

## Decisões tomadas (ver `docs/DECISOES.md`)
- Zero lógica de CPU na UI (`Wwpu.Core` intocado); apenas aba ativa atualiza durante `Run` contínuo.

## Arquivos principais (M4)
- `godot/Scripts/`: `NumberBase.cs`, `CpuRegsInspectorTab.cs`, `RamInspectorTab.cs`, `ProgramMemoryTab.cs`, `PortsPeripheralsTab.cs`, `FullStateTab.cs`, `DatapathPanel.cs`, `TraceBottomPanel.cs`, `Main.cs`, `SimulatorHost.cs`, `AssemblyEditorPanel.cs`, `SimulatorSettings.cs`

## Próximo passo — Marco M5 (GPU 4BAGP)
1. Em `Wwpu.Core` (ou dispositivo acoplado a `WwpuCpu` na variante `Gpu`): tabela editável de comandos carregada de `godot/gpu_commands.json` (fallback padrão 1..14), gatilho ao escrever em `OUT 6` (`x1=OUT2&F, x0=OUT3&F, y1=OUT4&F, y0=OUT5&F`).
2. Implementar `PND`, `DRW` (Bresenham SPEC §7), `MBS` (buffer→tela), `CSC`, `CSB`, `CEV` e `PXD` (pixel `(x0,y0)` do buffer → `IN 1`), mais stubs documentados para `CHR/NMB/MBC/CCH/CCB/CNB/NMD`, preenchendo `StepTrace.Gpu`.
3. Ligar os buffers e displays de caractere/7-segmentos da `LampPanel` aos dados reais da GPU e adicionar testes unitários em `Wwpu.Tests`.
