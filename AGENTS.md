# AGENTS.md — Guia para Agentes do WWPU Mini Simulator

## Leitura Obrigatória (Economia de Tokens)
1. Leia **apenas** `AGENTS.md` → `docs/HANDOFF.md` → `docs/SPEC.md` → `docs/DECISOES.md`.
2. **Nunca** releia `docs/WWPU_Mini_Technical_Report.md` nem `docs/PROMPT_MESTRE.md` inteiros; consulte só a seção citada se surgir dúvida.
3. Leia apenas os arquivos da tarefa, pelo caminho exato. Não explore o repositório inteiro sem necessidade.

## Arquitetura da Solução
- `src/Wwpu.Core/`: biblioteca C# pura (`net8.0`, `Nullable=enable`, tipos explícitos, determinística, **ZERO** referência ao Godot).
- Toda a lógica vive em `Wwpu.Core`: a CPU (`Step()` devolve `StepTrace`, registro imutável), o montador e a **sessão** (`SimulatorHost`: programa montado, traces, histórico de OUT, breakpoints, `RunBatch` com `StopReason`), formatação numérica (`NumberFormatter`), escala do clock (`ClockScale`), ajuste da tela (`LampFit`) e a referência das instruções da janela F1 (`InstructionCatalog`). A UI só desenha e liga eventos; não decide regra nenhuma.
- Na UI, `Main` é uma classe parcial dividida por responsabilidade: `Main.cs` (ciclo de vida, laço por quadro, atalhos), `Main.Layout.cs`, `Main.Run.cs`, `Main.Files.cs`.
- `src/Wwpu.Compiler/`: compilador de C e Python para assembly (`net8.0`, só depende de `Wwpu.Core`). `ProgramBuilder` entrega o programa montado com linhas do código-fonte; `docs/COMPILADOR.md` descreve decisões e limites.
- `tests/Wwpu.Tests/`: testes automatizados em xUnit (`net8.0`).
- `godot/`: projeto Godot 4.7.2 .NET (`Wwpu.Godot.csproj`), sem addons externos, consumindo `Wwpu.Core`.
- Hipóteses em aberto (Apêndice B) ficam isoladas em `SimulatorOptions.cs`, `Isa.cs` e `godot/gpu_commands.json` — documente qualquer ajuste em `docs/DECISOES.md`.

## Comandos Padrão
- Compilar tudo: `dotnet build WwpuMiniSimulator.sln --nologo -v q`
- Rodar testes: `dotnet test WwpuMiniSimulator.sln --nologo -v q` (trazer apenas falhas no chat)

## Marcos do Projeto (1 conversa por marco)
- **M0 Base**: solução, docs normativos (`SPEC`, `DECISOES`, `AGENTS`), projeto Godot 4.7.2.
- **M1 Núcleo**: `Isa.cs`, `Alu.cs`, flags, `CFG`, RAM, portas, `StepTrace`, `WwpuCpu`, testes A7 (`Opus 5.5` + `Sonnet 5.5`).
- **M2 Assembler**: assembler, desmontador, carregador `.hex`, testes (`Carbon High` + `Sonnet 5.5`).
- **M2R Auditoria**: revisão somente leitura contra `SPEC.md` → `docs/AUDITORIA_M2.md` (`Opus 5.5`).
- **M3 Interface base**: layout escuro PT-BR, editor `CodeEdit`, grade de lâmpadas `1×1`/`2×2` + texturas, controles (`Carbon High` + `Hydrogen`).
- **M4 Inspetor**: painéis da seção 3.3, `Estado completo`, trace 1000 linhas + CSV, datapath (`Carbon High` + `Hydrogen`/`Neon`).
- **M5 GPU**: 4BAGP, buffers, Bresenham, `PXD` (`Carbon High` + `Hydrogen`).
- **M6 Network (opcional)**: `STRX`/`LODX` e switch virtual (`Carbon High` + `Hydrogen`).
- **M7 Acabamento**: exemplos em `examples/`, README final, exportação desktop (`Hydrogen`).
- **M8 Auditoria final**: revisão somente leitura → `docs/AUDITORIA_FINAL.md` (`Opus 5.5`).

## Regras de Execução e Entrega
- Plano curto antes de editar (máx. 15 linhas com arquivos tocados). Planejador não edita código.
- Uma tarefa por vez, com critério de pronto objetivo; sem refatoração fora do escopo.
- Edite por trechos/diffs; nunca despeje arquivos inteiros no chat.
- Bug travado: após 3 tentativas falhas, pare e registre em `docs/BUG.md` (resolver em conversa nova com `Neon Extra`).
- Ao fim do marco: atualize `docs/HANDOFF.md` (documento vivo e completo: estado, ambiente, comandos, decisões, armadilhas e pendências, para quem chega sem contexto), faça commit com mensagem curta + push, responda em **até 10 linhas** e imprima:
  `PRÓXIMO: <planejador> + <executor>, conversa nova`
