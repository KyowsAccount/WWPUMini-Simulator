# WWPUMini-Simulator

Simulador completo da CPU **WWPU Mini** (*Whiskworks Processing Unit*, 8 bits, arquitetura Harvard sem pipeline, projetada em redstone por ZeroFlagged) em **Godot 4.7 .NET** com **C#**.

## Requisitos
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`global.json` fixa `8.0.x`)
- [Godot Engine 4.7.2 .NET](https://godotengine.org/) (compatível com `Godot.NET.Sdk/4.7.2`)

## Estrutura do Projeto
- `src/Wwpu.Core/`: núcleo puro da CPU em C# (`net8.0`, determinístico, sem dependências do Godot).
- `tests/Wwpu.Tests/`: suíte de testes automatizados em xUnit.
- `godot/`: projeto Godot 4.7 .NET (`project.godot`, cenas, scripts C#, texturas em `godot/textures/` e tabela `godot/gpu_commands.json`).
- `docs/`: especificação normativa ([SPEC.md](docs/SPEC.md)), hipóteses e pontos em aberto ([DECISOES.md](docs/DECISOES.md)), relatório técnico ([WWPU_Mini_Technical_Report.md](docs/WWPU_Mini_Technical_Report.md)) e handoff ([HANDOFF.md](docs/HANDOFF.md)).
- `examples/`: programas de exemplo em assembly WWPU Mini (a partir do M7).

## Como Compilar, Testar e Abrir
```bash
# Compilar toda a solução (.Core, .Tests e .Godot)
dotnet build WwpuMiniSimulator.sln --nologo -v q

# Executar os testes automatizados
dotnet test WwpuMiniSimulator.sln --nologo -v q
```

Para abrir no editor visual: importe `godot/project.godot` no **Godot 4.7.2 (.NET)**. O projeto já aponta `dotnet/project/solution_directory=".."` para usar `WwpuMiniSimulator.sln` na raiz.

## Referências Técnicas
- [Especificação técnica condensada (SPEC.md)](docs/SPEC.md)
- [Registro de decisões e hipóteses do Apêndice B (DECISOES.md)](docs/DECISOES.md)
- [Guia para agentes e marcos (AGENTS.md)](AGENTS.md)
