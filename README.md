# WWPUMini-Simulator

Simulador completo da CPU **WWPU Mini** (*Whiskworks Processing Unit*, 8 bits, arquitetura Harvard sem pipeline, projetada em redstone por ZeroFlagged), construído em **Godot 4.7.2 (.NET)** com **C#**.

## Requisitos
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`global.json` fixa `8.0.x` com roll-forward para SDKs compatíveis)
- [Godot Engine 4.7.2 — versão .NET](https://godotengine.org/) (com *Export Templates .NET* para gerar binários desktop)

## Estrutura do Projeto
- `src/Wwpu.Core/`: núcleo puro em C# (`net8.0`, `Nullable=enable`, determinístico, **zero** dependência do Godot): `Isa.cs`, `Alu.cs`, `CpuFlags.cs`, `CfgMode.cs`, `StepTrace.cs`, `WwpuCpu.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs`, `Gpu4Bagp.cs`, `SimulatorHost.cs` (sessão: traces, breakpoints, lotes de ciclos), `NumberBase.cs` (formatação), `ClockScale.cs` e `LampFit.cs`. A interface Godot só desenha: `Main.cs` + `Main.Layout.cs`/`Main.Run.cs`/`Main.Files.cs`.
- `tests/Wwpu.Tests/`: suíte xUnit cobrindo os 15 casos obrigatórios do Anexo A7, hipóteses B1–B10, assembler/desmontador/hex, GPU 4BAGP, matriz de conformidade (um teste por instrução, flag e modo) e execução dos exemplos.
- `godot/`: projeto Godot 4.7 .NET (`project.godot`, `Scenes/Main.tscn`, `Scripts/*.cs`, texturas 16×16 em `godot/textures/` e tabela editável `godot/gpu_commands.json`).
- `examples/`: programas prontos em assembly WWPU Mini (contador, overflow/SafeMode, loop BRC, modos CFG, portas, GPU 4BAGP, Network indireto).
- `scripts/`: gerador de texturas (`generate_lamp_textures.py`) e exportador desktop (`export_desktop.sh`).
- `docs/`: especificação normativa ([SPEC.md](docs/SPEC.md)), hipóteses e decisões ([DECISOES.md](docs/DECISOES.md)), relatório técnico ([WWPU_Mini_Technical_Report.md](docs/WWPU_Mini_Technical_Report.md)), auditorias ([AUDITORIA_M2.md](docs/AUDITORIA_M2.md), [AUDITORIA_FINAL.md](docs/AUDITORIA_FINAL.md)) e guia de agentes ([AGENTS.md](AGENTS.md)).

## Como Compilar, Testar e Rodar
```bash
# Compilar toda a solução (.Core, .Tests e .Godot)
dotnet build WwpuMiniSimulator.sln --nologo -v q

# Rodar todos os testes automatizados
dotnet test WwpuMiniSimulator.sln --nologo -v q

# Verificar que a interface cabe em 1280×720 lógicos em todas as abas (precisa do Godot 4.7.2 .NET no PATH)
dotnet build godot/Wwpu.Godot.csproj --nologo -v q
godot --headless --path godot -s ../scripts/check_ui_min_size.gd

# Teste de fumaça da interface: erro com coluna, breakpoint (margem e F9), Ctrl+S, abrir/salvar, tela inteira,
# "Até HLT/BP", janela F1 e nomes acessíveis dos controles
godot --headless --path godot -s ../scripts/ui_smoke.gd

# Contraste do tema: texto >= 4,5:1; bordas de controles, campos e trilho do slider >= 3:1
godot --headless --path godot -s ../scripts/check_ui_contrast.gd

# Estabilidade: com um programa rodando, nenhum controle muda de tamanho ou de lugar (todas as abas, log aberto e fechado)
godot --headless --path godot -s ../scripts/check_ui_estabilidade.gd

# Execução pela cena real: Debug nos lotes, .hex com mapa de linhas, PM em qualquer base e pelo teclado,
# campo IN com foco, arquivos alheios, nomes acessíveis (caminho absoluto do script; HOME temporário isola as preferências)
HOME=$(mktemp -d) godot --headless --path godot -s "$PWD/scripts/ui_execucao.gd"
```

Para conferir a interface em várias resoluções e escalas (precisa de Xvfb e do Godot; ver `docs/HANDOFF.md`):
```bash
GODOT=/caminho/do/godot bash scripts/check_ui_resolutions.sh   # 13 resoluções × 4 escalas; falha se algo ficar cortado ou inalcançável
```

Para abrir e executar o simulador visual:
1. Abra o **Godot 4.7.2 (.NET)** e importe `godot/project.godot`.
2. Pressione **F5** no Godot para iniciar a janela principal.
3. No editor de código da direita, escreva assembly (ou arraste um `.asm`/`.as`/`.hex` da pasta `examples/` para a janela) e pressione **F5** para montar e carregar (grava antes, se já houver arquivo). **Ctrl+S** salva (abre "Salvar" quando ainda não há arquivo) e monta. Erros aparecem na lista abaixo do editor com linha, coluna e, quando dá, "Quis dizer…?"; clicar num erro leva o cursor ao trecho. Clique na margem do editor para marcar um breakpoint (vale só em linhas com instrução e acompanha a aba Programa).

## Atalhos e Recursos da Interface
- **Instruções (`F1`):** janela com as 23 instruções (busca, sintaxe, campos coloridos, exemplo), a aba "Como escrever" (regras, flags, modos `CFG`, programa completo) e a aba "C e Python" (o que o compilador aceita). `Esc` ou `F1` fecham.
- **GPU em C e Python:** na variante GPU, `print("Hello, World!")` (ou `puts`/`printf` em C) mostra o texto no display de caracteres; `print(x)`/`number(x)` mostram um número; `pixel`, `line`, `show`, `clear` e `read_pixel` desenham na tela 16×16 (guia na janela F1 e em `docs/COMPILADOR.md`).
- **C e Python:** em "Linguagem", no editor, escolha C ou Python (ou abra um `.c` / `.py`) e aperte `F5`: o compilador gera o assembly, monta e carrega. "Ver assembly gerado" mostra o resultado (dá para copiar ou editar como assembly). Erros, linha do PC e breakpoints são os do seu código. Veja `docs/COMPILADOR.md` e `examples/09_fibonacci.c`, `10_primos.py`, `11_ordenacao.c`.
- **Execução:** `Espaço` (Executar/Pausar quando o editor não tem foco), `F10` (Passo), `F9` (breakpoint na linha do cursor), `Ctrl+R` (Reiniciar), `Executar N ciclos`, `Até HLT/BP`, slider logarítmico de clock (`0,14 Hz` a `2000 Hz`) e botão `Tempo real (7 s)`. Com o modo `Debug` do `CFG` ligado, só `Passo (F10)` avança: `Executar N`, `Até HLT/BP` e o clock não executam nada.
- **Memória:** o programa não tem limite de instruções (passando de 256 palavras, o montador acrescenta `PAGE` antes dos saltos e a aba Programa ganha páginas). A RAM tem **128 bytes por padrão**; o seletor **RAM** da barra de cima oferece 256 B, 1 KB, 4 KB e 64 KB (instrução `BANK` e bancos de 256 bytes na aba RAM). Os dois são extensões do simulador (decisões A14/A15 em `docs/DECISOES.md`): com os padrões a máquina é a original.
- **Janela ou tela cheia:** `F11` ou a caixa **Tela cheia (F11)** na barra de cima alterna entre os dois modos; a escolha fica salva e o programa abre do mesmo jeito da próxima vez.
- **Teclado na aba Programa:** `Enter` na coluna BP alterna o breakpoint; nas outras colunas leva o foco à linha do editor. Arquivos que abrem como programa: `.asm`, `.as`, `.c`, `.h`, `.py`, `.hex`.
- **Tela de Lâmpadas (`16×16`):** escalas `1×1` (`16×16` lâmpadas) e `2×2` (`32×32` lâmpadas) trocáveis em tempo real, zoom inteiro (`8..32 px`), grade e brilho opcionais, painel recolhível do Buffer de Vídeo e stubs de caracteres/7 segmentos. Preferências salvas em `user://settings.cfg`.
- **Inspetor Central:** seletor global de base (`Decimal`, `Hexadecimal`, `Binário`, `Com sinal`), destaque `verde = escrito` / `azul = lido`, abas `CPU` (próxima instrução da PM em 16 lâmpadas com os campos marcados, o que o último passo fez em português com os valores reais, `R0..R7` em 8 lâmpadas cada com leitura e escrita marcadas, flags, última operação da ULA e `CFG` com modo bancada), `RAM` (`16×8` + ASCII, bancos de 256 bytes, busca e edição por duplo clique), `Programa (PM)` (páginas de 256 endereços, breakpoints por clique e ligação endereço ↔ linha), `Portas & Perif.` (`IN 1–5` com 8 chaves, `OUT 1–6` + histórico, GPU 4BAGP e Rede (portas oficiais)), `Estado completo` (tabela unificada + copiar como texto) e `Datapath` (diagrama conceitual da Figura 1).
- **Trace:** log circular de 1000 linhas embaixo, com exportação em `.csv`. Começa recolhido (botão **Expandir**) para dar altura à tela de lâmpadas; a escolha fica salva.
- **Teclado opcional:** marque `Teclado → IN 2` e use `W, A, S, D, T, Y, J, K` (bits `0..7`) com o editor sem foco.

## Sintaxe do Assembly (ordem dos campos da instrução)
`ADD r1, r2, r3` (A, B, escrita) · `LDI r1, 127` · `STR r1, [5]` / `LOD r1, [5]` · `IN porta, rd` · `OUT porta, rb` · `JMP alvo` · `BRC flag, alvo` (flag `1..6` ou `PF`, `NF`, `ZF`, `NZF`, `NOF`, `OF`) · `CFG imediato` (um imediato de 8 bits: cada bit liga um modo, tudo de uma vez; `CFG 0x41` = `CFG ZeroReg|SafeMode`, `CFG 0` desliga todos).
Operandos separados por vírgula ou espaço (`OUT 1 7`, `BRC 3 127`); comentário com `;`; rótulos `nome:`; `.define NOME valor`. Layout da palavra de 16 bits e demais regras: [docs/SPEC.md](docs/SPEC.md). Arquivos `.hex` antigos (layout anterior) não valem. Compilador de C e Python → assembly: [docs/COMPILADOR.md](docs/COMPILADOR.md).

## Programas de Exemplo (`examples/`)

As [demos visuais](examples/demos/README.md) (Sierpinski, bolinha, espiral, crivo de Eratóstenes, Pong, Regra 30, hélice, `print("Hello, World!")` e escada de luz) desenham na tela de lâmpadas e nos displays da GPU em assembly, C e Python.
Os [programas avançados](examples/avancados/README.md) (SHA-1 e SHA-256 de `abc`, CRC-32, teste de Network, teste de teclado, Tron, jogo da velha, cobrinha e um contador de 0 a 255) usam a memória estendida; o guia de comandos de C e Python é `docs/TUTORIAL_C_PYTHON.md`.
O [kit de testes em Assembly, C e Python](examples/kit/README.md) traz sete programas WWPU, oito cenários e um passo a passo para conferir as saídas nas três linguagens.

| Arquivo | Variante | O que demonstra |
|---|---|---|
| `01_contador.asm` | Normal | Contador `0..10` com `.define`, `ADI`, `SUB`, `BRC NZF` e saída em `OUT 1` |
| `02_soma_com_overflow.asm` | Normal | Casos A7 (`127+1`, `255+1`, `250+10`) e saturação com `CFG SafeMode` |
| `03_loop_com_brc.asm` | Normal | Loop somando `1..10 = 55`, gravando em `RAM[0]` e `OUT 1` |
| `04_uso_de_cfg.asm` | Normal | `ZeroReg`, `FlagsLock`, `RomMode` e `IgnoreJMPs` |
| `05_teste_de_portas.asm` | Normal | Independência dos bancos `IN`/`OUT` e seleção de porta pelo campo da instrução |
| `06_gpu_4bagp_demo.asm` | GPU | Linha Bresenham (`DRW`), ponto (`PND`), `MBS` e consulta (`PXD` → `IN 1`) |
| `07_network_indireto.asm` | Network | Acesso indireto à RAM com `OUT 6`, `STRX` e `LODX` |
| `08_busca_binaria.asm` | Network | Busca binária numa tabela ordenada de 16 bytes (`IN 1` = valor, `OUT 1` = índice ou 255); compara com `SUB` + `PF`/`ZF` |
| `09_fibonacci.c` | Normal | Fibonacci em C (selecione a linguagem C) |
| `10_primos.py` | Normal | Primos menores que 50 em Python, com função e laço `while` |
| `11_ordenacao.c` | Normal / Network | Ordenação por bolhas em C com índice de vetor variável |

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

## Baixar o executável (Windows)
Em [Releases](../../releases) baixe `WWPUMiniSimulator-windows.zip`, extraia a pasta inteira e abra `WWPUMiniSimulator.exe`. O `.exe` e o `.pck` precisam ficar juntos (o runtime do .NET vai dentro do `.pck`: não precisa instalar nada); `textures/` e `gpu_commands.json` ao lado são opcionais e editáveis. A pasta `examples/` do zip traz os exemplos e as demos: use **Abrir...** e escolha um arquivo dela.
Os releases são gerados pelo workflow `Release Windows` (Actions → Run workflow, ou `git tag v1.0.0 && git push origin v1.0.0`).
