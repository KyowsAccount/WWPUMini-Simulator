# HANDOFF — M0, M1, M2, M2R e M3 Concluídos

## O que está pronto
- **M0–M2R (`src/Wwpu.Core/`, `tests/Wwpu.Tests/`):** núcleo determinístico (`Isa`, `Alu`, `CpuFlags`, `CfgMode`, `StepTrace`, `WwpuCpu`, `Assembler`, `Disassembler`, `HexLoader`), auditoria `AUDITORIA_M2.md`, **171/171** testes passando.
- **M3 (`godot/`, `scripts/`):**
  - Texturas 16×16 pixel art geradas em `godot/textures/{lamp_off,lamp_on}.png` via `scripts/generate_lamp_textures.py` (substituíveis por PNGs do usuário).
  - `LampMatrixControl` (`_Draw()` sob demanda, `TextureFilter.Nearest`, `1×1`/`2×2`, zoom `8..32`, grade e bloom) + `LampPanel` (TELA + BUFFER DE VÍDEO recolhível + stubs char/7-seg).
  - `AssemblySyntaxHighlighter` + `AssemblyEditorPanel` (`CodeEdit`, nº linhas, erros clicáveis, linha do `PC`).
  - `Main.cs` + `Main.tscn`: tema escuro monoespaçado PT-BR, controles (`Espaço`, `F10`, N ciclos, Até HLT/BP, `Ctrl+R`, slider log `0,14..2000 Hz`, `Tempo real (7 s)`, `F5`/`Ctrl+S`, Abrir/Salvar, drag-drop `.asm`/`.hex`, variante, `Teclado → IN 2`), trace recolhível e `SimulatorSettings` (`user://settings.cfg`).

## Decisões tomadas (ver `docs/DECISOES.md`)
- `Teclado → IN 2` mapeia `WASD+TYJK` nos bits `0..7` quando o editor não tem foco.
- `Wwpu.Core` continua 100% puro e inalterado (zero lógica de CPU na UI).

## Arquivos principais
- `scripts/generate_lamp_textures.py` | `godot/textures/lamp_{off,on}.png`
- `godot/Scripts/`: `Main.cs`, `SimulatorHost.cs`, `SimulatorSettings.cs`, `UiThemeFactory.cs`, `LampTextureProvider.cs`, `LampMatrixControl.cs`, `LampPanel.cs`, `AssemblySyntaxHighlighter.cs`, `AssemblyEditorPanel.cs`

## Próximo passo — Marco M4 (Inspetor completo, Trace CSV e Datapath)
1. Substituir abas stub centrais em `godot/Scripts/` pelos painéis completos da SPEC §8 (seletor global de base Dec/Hex/Bin/Sinal, verde=escrito, azul=lido): `Flags`, `Registradores` (`Ra/Rb/Rd`, estado `R0`), `CPU interna` (palavra 16b colorida por campo), `CFG` (8 chaves modo bancada), `RAM` (`16×8` + ASCII, edição duplo clique, busca), `Memória de Programa` (256 endereços, breakpoints por clique, endereço ↔ linha), `Portas` (`IN 1..5` + `OUT 1..6` + histórico), `GPU`/`Rede` stub, e aba `Estado completo` (tabela + copiar texto).
2. Expandir log de execução para tabela/trace circular de 1000 linhas com exportação CSV.
3. Criar aba `Datapath` conceitual (blocos da Figura 1 marcados como conceitual, destaque de blocos/setas e valores nos barramentos via `StepTrace`).
