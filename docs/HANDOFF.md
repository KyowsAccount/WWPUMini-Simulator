# HANDOFF — M0, M1, M2 e M2R Concluídos

## O que está pronto
- **M0:** `WwpuMiniSimulator.sln`, `Wwpu.Core` (`net8.0`, zero Godot), `Wwpu.Tests` (xUnit), projeto Godot 4.7.2 (`godot/`), `SPEC.md`, `DECISOES.md`, `AGENTS.md`, `gpu_commands.json`.
- **M1 (`src/Wwpu.Core/`):** `Isa.cs`, `Alu.cs` (`ComputeNf` TODO), `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs` (96 testes incl. A7 + B2–B10).
- **M2 (`src/Wwpu.Core/`):** `Assembler.cs` (2 passos, `.define`, rótulos, mapa linha↔endereço, erros com linha), `Disassembler.cs`, `HexLoader.cs` (75 testes).
- **M2R (`docs/AUDITORIA_M2.md`):** auditoria somente leitura aprovada (**0** críticas, **0** médias, **4** baixas não bloqueantes D1–D4 para polir antes do M8).
- **Testes:** `dotnet test` passando **171/171** (`0` erros, `0` avisos).

## Decisões tomadas (ver `docs/DECISOES.md`)
- Godot 4.7.2 .NET (`net8.0`). Hipóteses B1–B10 em `SimulatorOptions`, `Isa.cs`, `Alu.ComputeNf()` e `godot/gpu_commands.json`.
- `CpuSnapshot.Inputs[1..5]` e `Outputs[1..6]` são indexados em base 1 (índice `0` ignorado na UI).

## Arquivos principais
- `src/Wwpu.Core/`: `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`
- `godot/`: `Wwpu.Godot.csproj`, `project.godot`, `Scenes/Main.tscn`, `Scripts/Main.cs`, `gpu_commands.json`
- `docs/SPEC.md` | `docs/DECISOES.md` | `docs/AUDITORIA_M2.md` | `AGENTS.md`

## Próximo passo — Marco M3 (Interface base em `godot/`)
1. Layout escuro PT-BR monoespaçado: barra de controle topo, lâmpadas esq., painel central placeholder/abas (M4), `CodeEdit` dir. (realce sintaxe, nº linhas, erros assembler, linha do `PC`), trace recolhível baixo.
2. Grade de lâmpadas em controle único `_Draw()` sob demanda (TELA `16×16` + BUFFER recolhível + stubs char/7-seg), escalas `1×1` (`16×16`) e `2×2` (`32×32`) ao vivo, zoom `8..32` (passo 8), linhas e bloom opcionais, salvo em `user://settings.cfg`.
3. Texturas 16×16 `godot/textures/lamp_off.png` e `lamp_on.png` (`TextureFilter.Nearest`, arte própria gerada no projeto, override se o usuário substituir os PNGs).
4. Controles: Run/Pause (`Espaço`), Step (`F10`), N ciclos, até HLT/breakpoint, Reset (`Ctrl+R`), slider log `0,14..2000 Hz` + `Tempo real (7 s)`, Montar+Carregar (`Ctrl+S`/`F5`), drag-and-drop `.asm`/`.hex`, abrir/salvar, variante, escala, opcional teclado → `IN 2`.
