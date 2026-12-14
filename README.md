# WWPUMini-Simulator

Simulador completo da CPU **WWPU Mini** (*Whiskworks Processing Unit*, 8 bits, arquitetura Harvard sem pipeline, projetada em redstone por ZeroFlagged), construído em **Godot 4.7.2 (.NET)** com **C#**.

## Requisitos
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`global.json` fixa `8.0.x` com roll-forward para SDKs compatíveis)
- [Godot Engine 4.7.2 — versão .NET](https://godotengine.org/) (com *Export Templates .NET* para gerar binários desktop)

## Estrutura do Projeto
- `src/Wwpu.Core/`: núcleo puro em C# (`net8.0`, `Nullable=enable`, determinístico, **zero** dependência do Godot): `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`, `Gpu4Bagp.cs` e `VirtualNetworkSwitch.cs`.
- `tests/Wwpu.Tests/`: suíte xUnit cobrindo os 15 casos obrigatórios do Anexo A7, hipóteses B1–B10, assembler/desmontador/hex, GPU 4BAGP, switch virtual Network e execução de todos os exemplos.
- `godot/`: projeto Godot 4.7 .NET (`project.godot`, `Scenes/Main.tscn`, `Scripts/*.cs`, texturas 16×16 em `godot/textures/` e tabela editável `godot/gpu_commands.json`).
- `examples/`: programas prontos em assembly WWPU Mini (contador, overflow/SafeMode, loop BRC, modos CFG, portas, GPU 4BAGP, Network indireto e switch virtual).
- `scripts/`: gerador de texturas (`generate_lamp_textures.py`) e exportador desktop (`export_desktop.sh`).
- `docs/`: especificação normativa ([SPEC.md](docs/SPEC.md)), hipóteses e decisões ([DECISOES.md](docs/DECISOES.md)), relatório técnico ([WWPU_Mini_Technical_Report.md](docs/WWPU_Mini_Technical_Report.md)), auditorias ([AUDITORIA_M2.md](docs/AUDITORIA_M2.md), [AUDITORIA_FINAL.md](docs/AUDITORIA_FINAL.md)) e guia de agentes ([AGENTS.md](AGENTS.md)).

## Como Compilar, Testar e Rodar
```bash
# Compilar toda a solução (.Core, .Tests e .Godot)
dotnet build WwpuMiniSimulator.sln --nologo -v q

# Rodar todos os testes automatizados
dotnet test WwpuMiniSimulator.sln --nologo -v q
```

Para abrir e executar o simulador visual:
1. Abra o **Godot 4.7.2 (.NET)** e importe `godot/project.godot`.
2. Pressione **F5** no Godot para iniciar a janela principal.
3. No editor de código da direita, escreva assembly (ou arraste um `.asm`/`.as`/`.hex` da pasta `examples/` para a janela) e pressione **Ctrl+S** ou **F5** para montar e carregar.

## Atalhos e Recursos da Interface
- **Execução** — `Espaço` executa ou pausa fora dos campos de texto. `F10` avança um passo e `Ctrl+R` reinicia a CPU. `Executar N` e `Até HLT/BP` param ao ativar `Debug`. Enquanto ele estiver ligado, avance com `Passo (F10)`. O clock vai de 0,14 a 2000 Hz, com a opção `Tempo real (7 s)`.
- **Navegação** — Use `Ctrl +`, `Ctrl -` e `Ctrl 0` para ampliar, reduzir e restaurar a escala. Na aba Programa, `Enter` na coluna BP alterna o breakpoint. Nas outras colunas, leva à linha correspondente no editor. Na RAM, `Enter` edita o byte selecionado.
- **Tela de Lâmpadas (`16×16`):** escalas `1×1` (`16×16` lâmpadas) e `2×2` (`32×32` lâmpadas) trocáveis em tempo real, zoom inteiro (`8..32 px`), grade e brilho opcionais, painel recolhível do Buffer de Vídeo e stubs de caracteres/7 segmentos. Preferências salvas em `user://settings.cfg`.
- **Inspetor Central:** seletor global de base (`Decimal`, `Hexadecimal`, `Binário`, `Com sinal`), destaque `verde = escrito` / `azul = lido`, abas `CPU & Regs` (palavra 16b colorida, LEDs de flags + `q` 9b, `R0..R7` com `Ra/Rb/Rd`, `CFG` com modo bancada), `RAM` (`16×8` + ASCII, busca e edição por duplo clique), `Programa (PM)` (256 endereços, breakpoints por clique e ligação endereço ↔ linha), `Portas & Perif.` (`IN 1–5` com 8 chaves, `OUT 1–6` + histórico, GPU 4BAGP e Switch virtual Network), `Estado completo` (tabela unificada + copiar como texto) e `Datapath` (diagrama conceitual da Figura 1).
- **Trace:** log circular de 1000 linhas recolhível embaixo com exportação em `.csv`.
- **Teclado opcional** — Marque `Teclado → IN 2` e use `W, A, S, D, T, Y, J, K` (bits `0..7`) fora dos campos de texto. Em Network com o switch ativo, `IN 1` e `IN 2` exibem o dado e o estado da fila de recepção. Desative o switch para voltar a editar essas entradas ou usar o teclado em `IN 2`.

## Programas de Exemplo (`examples/`)

O [kit de testes em Assembly, C e Python](examples/kit/README.md) traz sete programas WWPU, oito cenários e um passo a passo para conferir as saídas nas três linguagens.

| Arquivo | Variante | O que demonstra |
|---|---|---|
| `01_contador.asm` | Normal | Contador `0..10` com `.define`, `ADI`, `SUB`, `BRC NZF` e saída em `OUT 1` |
| `02_soma_com_overflow.asm` | Normal | Casos A7 (`127+1`, `255+1`, `250+10`) e saturação com `CFG SafeMode, 1` |
| `03_loop_com_brc.asm` | Normal | Loop somando `1..10 = 55`, gravando em `RAM[0]` e `OUT 1` |
| `04_uso_de_cfg.asm` | Normal | `ZeroReg`, `FlagsLock`, `RomMode` e `IgnoreJMPs` |
| `05_teste_de_portas.asm` | Normal | Independência dos bancos `IN`/`OUT` e seleção de porta pelo campo da instrução |
| `06_gpu_4bagp_demo.asm` | GPU | Linha Bresenham (`DRW`), ponto (`PND`), `MBS` e consulta (`PXD` → `IN 1`) |
| `07_network_indireto.asm` | Network | Acesso indireto à RAM com `OUT 6`, `STRX` e `LODX` |
| `08_network_switch_loopback.asm` | Network | `STRX`/`LODX` junto com envio/recepção via switch virtual em loopback |

## Customização (Texturas e Comandos GPU)
- **Texturas das lâmpadas:** gere novamente os padrões com `python3 scripts/generate_lamp_textures.py` ou substitua `lamp_off.png` e `lamp_on.png` em `godot/textures/` (ou em `textures/` ao lado do executável exportado).
- **Códigos da GPU:** os códigos provisórios `1..14` da 4BAGP ficam em `godot/gpu_commands.json` e podem ser editados sem recompilar o código.

## Exportação Desktop (Linux / Windows)
1. No Godot 4.7.2 (.NET), abra `godot/project.godot`, instale os *Export Templates (.NET)* e importe/copie `godot/export_presets.cfg.example` para `godot/export_presets.cfg` (ou crie os presets em **Projeto → Exportar**).
2. Exporte pela UI do Godot ou execute o script de apoio:
   ```bash
   ./scripts/export_desktop.sh Linux /caminho/para/godot
   # ou:
   ./scripts/export_desktop.sh "Windows Desktop" /caminho/para/godot
   ```
   O script valida os testes, gera o executável em `exports/` e copia `textures/` e `gpu_commands.json` para a pasta de saída.
