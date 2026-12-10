# CLAUDE.md — WWPU Mini Simulator
Fale em português. Veja AGENTS.md (arquitetura, comandos) e docs/HANDOFF.md (estado).

## Regras
- Sessão principal em Sonnet. Subagentes em `.claude/agents/`: `advisor` (opus, só leitura; só para arquitetura ou auditoria final) e `pesquisa` (haiku, só leitura; buscas e resumo de testes).
- Leia só `docs/SPEC.md` (+ `docs/DECISOES.md` se preciso). Nunca o relatório técnico inteiro.
- Se algo exigir mudar a especificação, pare e pergunte.
- Um erro por vez, na ordem pedida, com teste de regressão escrito antes da correção.
- Respostas de tarefa: até 10 linhas. Sem despejar arquivos no chat.
- Edição mínima (ponytail): sem abstração ou opção que ninguém pediu.

## Estrutura
- `src/Wwpu.Core`: lógica pura em C# (sem Godot). Testável com xUnit.
- `godot/`: UI Godot 4.7.2 .NET. `Main.cs` monta a UI; `UiThemeFactory.cs` tem tema e paleta.
- `tests/Wwpu.Tests`: xUnit.

## Comandos
- `dotnet build WwpuMiniSimulator.sln --nologo -v q`
- `dotnet test WwpuMiniSimulator.sln --nologo -v q` (relate só as falhas)

## Tela e acessibilidade
- Janela dimensionada por `WindowFit` (92% da área útil); `project.godot` usa stretch `canvas_items`/`expand`, base 1280×720.
- Largura mínima lógica da UI deve ficar ≤ 1280. Barras de controle usam `HFlowContainer` (quebram linha).
- Ctrl +/−/0 muda a escala da UI (salva em settings). Foco de teclado visível no tema.
- Texto ≥ 4.5:1, bordas de controles ≥ 3:1 (paleta em `UiThemeFactory`).
