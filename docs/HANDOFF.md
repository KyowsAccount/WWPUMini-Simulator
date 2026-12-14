# HANDOFF — Projeto Concluído (M0 a M8 Finalizados)

## Estado final
- **M0–M2R:** solução `.sln` (`net8.0`), documentação normativa (`SPEC.md`, `DECISOES.md`, `AGENTS.md`), núcleo puro `Wwpu.Core` (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`) e auditoria M2R (D1–D4 e D5a corrigidos).
- **M3–M5 (`godot/`, `scripts/`):** interface Godot 4.7.2 .NET PT-BR — grade de lâmpadas `_Draw()` (`1×1`/`2×2`, zoom `8..32`, `lamp_off.png`/`lamp_on.png`), inspetor completo (6 abas + base global + `Estado completo` + `Datapath` Figura 1), trace 1000 linhas + CSV e GPU 4BAGP (`gpu_commands.json`, `PND`, `DRW` Bresenham, `MBS`, `CSC`, `CSB`, `CEV`, `PXD` → `IN 1`, stubs).
- **M6 (`VirtualNetworkSwitch.cs`):** switch virtual desacoplado fora de `WwpuCpu` (`OUT 1=TX`, `OUT 2=dest`, `IN 1=RX`, `IN 2=status`, preservando `OUT 6` para `STRX`/`LODX`), loopback, eco Nó 1 e painel Rede.
- **M7 (`examples/`, `README.md`, `scripts/`):** 8 exemplos (`01_contador.asm`..`08_network_switch_loopback.asm`), `README.md` final, `godot/export_presets.cfg.example` e `scripts/export_desktop.sh`.
- **M8 (`docs/AUDITORIA_FINAL.md`):** auditoria final **somente leitura** concluída — veredito **APROVADO — PRONTO PARA ENTREGA** (**0** críticas, **0** médias, **3** observações baixas `O1`–`O3`).

## Verificação mais recente
- `dotnet build WwpuMiniSimulator.sln --nologo -v q`: **0 erros, 0 avisos**.
- `dotnet test WwpuMiniSimulator.sln --nologo -v q` passou em **222/222** testes, incluindo os 15 casos A7.
- Godot 4.7.2 .NET no Linux, com e sem janela. A cena passou em `tests/godot/ExecutionTests.gd`. Os oito exemplos chegaram a HLT com os resultados esperados.

## Arquivos principais
- `src/Wwpu.Core/`: núcleo determinístico sem Godot (`WwpuCpu`, `Isa`, `Alu`, `Assembler`, `Gpu4Bagp`, `VirtualNetworkSwitch`, etc.).
- `tests/Wwpu.Tests/` cobre A7, B1–B10, assembler/hex, GPU, Network, exemplos e Collatz.
- `godot/`: `project.godot`, `Scenes/Main.tscn`, `Scripts/*.cs`, `gpu_commands.json`, `textures/`, `export_presets.cfg.example`.
- `docs/`: `AUDITORIA_FINAL.md`, `AUDITORIA_M2.md`, `SPEC.md`, `DECISOES.md`.

## Como abrir e exportar localmente
1. Abra `godot/project.godot` no **Godot Engine 4.7.2 (.NET)** e pressione **F5** (consulte `README.md`).
2. Para gerar binários desktop com templates instalados: `./scripts/export_desktop.sh Linux /caminho/para/godot`.

## Pós-M8 — tela e acessibilidade
- Janela não cabia no monitor (1440×900 fixo, sem stretch): agora `WindowFit` (Core) + stretch `canvas_items` 1280×720, mín. 960×600, barras com `HFlowContainer`.
- Ctrl +/−/0 escala a UI; tema novo (grafite + âmbar, foco visível, contraste maior).
- Verificados o editor nas seis abas a 1280×720 e o foco ao ampliar para 160% a 960×600.

## Revisão de execução pós-M8
- Lotes respeitam Debug. A PM acompanha o editor de `.hex`. Entradas do switch, eco e Reset têm testes de regressão.
- O núcleo da CPU e as hipóteses B1–B10 foram preservados.
- [Reproduções, comandos de validação e limitações](REVISAO_EXECUCAO.md).

## Kit de testes em três linguagens
- [Sete programas e oito cenários](../examples/kit/README.md) com saídas conferidas em C, Python, no núcleo e no Godot. Execute o filtro xUnit `FullyQualifiedName~Kit_ConfereSaidas` para repetir a verificação do núcleo.
