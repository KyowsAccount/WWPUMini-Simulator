# Registro de Decisões e Hipóteses (`DECISOES.md`)

Este documento registra todas as decisões arquiteturais e hipóteses adotadas para os pontos deixados em aberto no **Apêndice B** de `docs/WWPU_Mini_Technical_Report.md` (v1.0) e indicados no **Anexo A** do Prompt Mestre. Nenhuma hipótese foi inventada em silêncio: todas estão isoladas em `src/Wwpu.Core/SimulatorOptions.cs`, `Isa.cs`, `Alu.cs` ou `godot/gpu_commands.json`.

> **Atenção:** a seção final "Decisões do autor (12/12/2026)" substitui qualquer ponto abaixo que conflite com ela (B1, B2, B4, B5, B6, B10 e as decisões 7, 12, 13 e 24).

## Resumo por Ponto em Aberto (Apêndice B)

| Ref. | Ponto em aberto no relatório | Hipótese adotada no simulador | Onde está isolado / Como alterar |
|---|---|---|---|
| **B1** | Posição dos bits na palavra de 16 bits, ordem dos campos, bits não usados e largura do imediato de `ADI`/`SUI` | Codificação fixa em `Isa.cs`: opcode em `[15:11]`, `A` em `[10:8]`, `B` em `[7:5]`, `D` em `[4:2]`; `ADI`/`SUI`/`LDI` usam `imm8` em `[7:0]`; `STR`/`LOD` usam `addr7` em `[6:0]`; bits não usados = `0` | `src/Wwpu.Core/Isa.cs` (métodos `Encode*` e `Decode`) |
| **B2** | Palavra extra histórica em `JMP`/`BRC`, seletores de `BRC`, largura por instrução, overflow de `PC` e `IgnoreJMPs` | Todas as instruções ocupam **1 palavra** e **1 ciclo** (`CPI = 1`), com alvo de 8 bits em `[7:0]`. `PC` faz wrap mod 256 (`(PC + 1) & 0xFF`). Seletores `BRC`: `1=OF`, `2=!OF`, `3=ZF`, `4=!ZF`, `5=PF`, `6=NF`; `0` e `7` reservados (nunca desviam). `IgnoreJMPs` avança para `(PC + 1) & 0xFF` | `src/Wwpu.Core/Isa.cs` e `src/Wwpu.Core/WwpuCpu.cs` |
| **B3** | Estado inicial após Reset e comportamento após `HLT` | `Reset()` zera `PC`, `R0..R7`, `RAM`, flags, `CFG`, portas de entrada/saída, contadores e `Halted = false` (opção para preservar ou limpar PM). `HLT` define `Halted = true` e preserva flags; chamadas a `Step()` com `Halted == true` retornam no-op com aviso sem alterar estado até `Reset()` | `src/Wwpu.Core/WwpuCpu.cs` (`Reset()`, `Step()`) |
| **B4** | Definição física de `NF`, 9º bit em `SUB`/`SUI` e operações lógicas, e ordem entre saturação e flags | `NF = !PF` em função única com comentário `TODO`. Em `SUB`/`SUI`, `q = (a - b) & 0x1FF` (bit 8 = borrow quando `a < b`). Operações lógicas têm `OF = 0`. Com `SafeMode`, os flags observam o resultado bruto antes da saturação | `Alu.ComputeNf()` (`TODO`), `Alu.cs`, `SimulatorOptions.SafeModeFlagsUseRawResult` (padrão `true`) |
| **B5** | Comportamento elétrico de `ZeroReg` em `R0`, persistência do byte guardado e opção legada `r0_latches_result` | Com `ZeroReg = 1`, ler `R0` devolve `0` e escrever em `R0` é ignorado, mas o byte interno de `R0` **não** é apagado (reaparece ao desligar `ZeroReg`). Opção `R0LatchesResult` copiada de anotação antiga começa desligada (`false`) | `WwpuCpu.cs`, `StepTrace.cs`, `SimulatorOptions.R0LatchesResult` (padrão `false`) |
| **B6** | Prioridade entre `RomMode` e `RCWCRAM`, side-effect de leitura em `RCWCRAM`, `SafeMode` + `FlagsLock`/`SUB`, e unidade do passo `Debug` | `RomMode + RCWCRAM` simultâneos: `RomMode` bloqueia a escrita e leitura retorna `0`. Leitura em `RCWCRAM` retorna `0` **sem apagar** a célula na RAM. `SafeMode` usa `q_8` combinacional (funciona mesmo com `FlagsLock = 1`) e satura para `255` também em `SUB`/`SUI` quando `q_8 = 1`. Cada passo em `Debug` executa 1 instrução (`Step()`) | `SimulatorOptions.RomModeOverridesRcwCramWrite` (`true`), `RcwCramReadClearsCell` (`false`), `SafeModeSaturatesSubtractionBorrow` (`true`) |
| **B7** | Ordem de bits dos "4 primeiros bits" na GPU, portas inválidas, borda de captura e ciclos por instrução | Extração nos 4 bits menos significativos (`valor & 0x0F`). Portas fora de `IN 1..5` ou `OUT 1..6`: leitura retorna `0`, escrita é ignorada e um aviso é registrado no `StepTrace`. `CPI = 1` | `WwpuCpu.cs`, `Gpu4Bagp.cs` |
| **B8** | Códigos binários dos 14 comandos GPU, grafia `PND`/`PNT`, primitiva de `DRW`, formato de `CHR`/`NMB` e escopo de `CEV` | Tabela editável `godot/gpu_commands.json` marcada como `"provisional": true` com códigos `1..14` na ordem da Tabela 7 do relatório. Adota grafia `PND` (ponto `(x0,y0)` no buffer) e `DRW` como Bresenham `(x0,y0)→(x1,y1)` no buffer; `CEV` limpa tela, buffers e displays. **Atualizado em 14/12/2026 (A16):** `DRW` = Bresenham (confirmado pelo autor), `PND` confirmado, `MBC/CCH/CCB/CNB` completos; seguem provisórios os códigos 1..14 e o formato de `CHR/NMB/NMD` | `godot/gpu_commands.json`, `Gpu4Bagp.cs` |
| **B9** | Gatilho/strobe de execução da GPU, busy/ready e formato de retorno de `PXD`/`NMD` | Comando dispara sincronamente ao escrever em `OUT 6`. Sem latência/busy por padrão. `PXD` escreve `0` ou `1` (pixel `(x0,y0)` do buffer de vídeo) em `IN 1`; `NMD` inicia como stub | `Gpu4Bagp.cs`, `SimulatorOptions` |
| **B10** | Opcodes e argumentos de `STRX`/`LODX`, fonte do endereço indireto e endereços `128..255` | Opcodes `10101` (`STRX`: `A=Rs, B=Rj`) e `10110` (`LODX`: `A=Rd, B=Rj`). Padrão `IndirectMode = Port6` (último valor escrito em `OUT 6`), alternável para `Register` (`R[Rj]`). Endereços `128..255` são mascarados com `& 0x7F`. Respeitam `RomMode`, `RCWCRAM` e `ZeroReg` | `Isa.cs`, `SimulatorOptions.IndirectMode` (`Port6`), `SimulatorOptions.MaskIndirectRamAddress` (`true`) |

## Decisões Gerais de Engenharia e Ambiente (M0)

1. **Opcodes indefinidos:** Qualquer opcode não mapeado na variante ativa (incluindo `STRX`/`LODX` quando `Variant != CpuVariant.Network`) executa como `NOP` e emite aviso no `StepTrace` (`SimulatorOptions.UndefinedOpcodeActsAsNop = true`).
2. **Versão do Godot e .NET:** Projeto Godot configurado para **Godot 4.7.2 .NET** (`Godot.NET.Sdk/4.7.2`) com **`net8.0`**, `Nullable=enable`, tipos explícitos preferidos (`.editorconfig`), zero addons externos.
3. **Solução e organização:** `WwpuMiniSimulator.sln` na raiz da solução com `dotnet/project/solution_directory=".."` em `godot/project.godot`, para que o editor do Godot reconheça a mesma solução que contém `src/Wwpu.Core`, `tests/Wwpu.Tests` e `godot/Wwpu.Godot.csproj`.
4. **Identificação do arquivo de entrada:** A transcrição em texto do relatório técnico foi versionada em `docs/WWPU_Mini_Technical_Report.md` (equivalente integral ao `WWPU_Mini_Technical_Report.pdf` v1.0 de 16/11/2026).

## Decisões de implementação do M1 (`Wwpu.Core`)

5. **HLT:** o `PC` permanece no endereço do `HLT` (não avança). `Step()` em CPU parada devolve `StepTrace` com `Executed = false` e aviso, sem mudar estado nem contadores.
6. **Reset:** `WwpuCpu.Reset()` preserva a memória de programa (só `LoadProgram()` a altera). Entradas `IN 1..5` voltam a 0 (inclusive valores colocados pelo usuário).
7. **`R0LatchesResult`:** quando ligada (e `ZeroReg` desligado), *toda* escrita em registrador (ALU, LOD, IN, MOV, LDI) é copiada também em `R0`.
8. **`CFG`:** [superado pela A13: o CFG agora é um imediato de 8 bits, o bit 7 é guardado e não há aviso] modo 7 (reservado) não alterava o vetor e gerava aviso no trace. O modo `Debug` só liga o bit; a parada do clock automático é responsabilidade da UI (M3). `SetCfg()` (modo bancada) também ignora o bit 7.
9. **SafeMode + `FlagsLock`:** a saturação usa o 9º bit bruto (`q_8`) e acontece mesmo com `FlagsLock` ligado; só o armazenamento dos flags é bloqueado. Com `SafeModeFlagsUseRawResult = false`, os flags são calculados sobre o valor saturado (`q = 0x1FF`).
10. **STRX/LODX:** `STRX Rs,[Rj]` usa `A=Rs`, `B=Rj`; `LODX Rd,[Rj]` usa `A=Rd`, `B=Rj`. No modo `Port6` o campo `B` é ignorado. Com `MaskIndirectRamAddress = false`, endereço ≥ 128 ignora o acesso com aviso (`LODX` grava 0 no destino). `STRX/LODX` fora da variante `Network` = NOP com aviso.
11. **GPU (M5):** o M1 só guarda o valor de `OUT 2..6`; nenhum comando é disparado e `IN 1` não tem retorno de GPU ainda. `StepTrace.Gpu` e `GpuEvent` são apenas espaço reservado.

## Decisões de implementação do M2 (Assembler, Desmontador e `.hex`)

12. **Sintaxe de `STR`/`LOD` e `STRX`/`LODX`:** `STR`/`LOD` exigem colchetes no endereço (`STR Ra, [m]`, literais `0..127` ou `.define`, não aceitam rótulos de PM para preservar separação Harvard). `STRX`/`LODX` aceitam forma completa (`STRX Rs, [Rj]`) e forma curta de 1 operando (`STRX Rs`, usando `B = 0`, prática no modo `Port6`). Fora da variante `Network`, o assembler emite aviso com linha.
13. **Condições do `BRC`:** aceita `OF`, `NOF`/`!OF`, `ZF`, `NZF`/`!ZF`, `PF` e `NF` (case-insensitive). O desmontador emite forma canônica `NOF`/`NZF`; seletores reservados (`0`/`7`) são desmontados com comentário `; condicao reservada`.
14. **Formato `.hex`:** `HexLoader.Export` gera uma palavra por linha em 4 dígitos hexadecimais maiúsculos (`X4`); `HexLoader.Parse` aceita prefixo opcional `0x`, comentários `;`, linhas em branco e valida o limite de 256 palavras.

## Decisões de implementação do M3 (Interface Base Godot)

15. **Mapeamento opcional `Teclado → IN 2`:** quando habilitado e nenhum campo de texto está em foco, as teclas `W, A, S, D, T, Y, J, K` correspondem aos bits `0..7` de `IN 2` (`W=bit 0`, `A=bit 1`, `S=bit 2`, `D=bit 3`, `T=bit 4`, `Y=bit 5`, `J=bit 6`, `K=bit 7`), seguindo a convenção de controles do BatPU-2 citada no Prompt Mestre.
16. **Ordem de busca das texturas de lâmpada:** `LampTextureProvider` procura `lamp_off.png` e `lamp_on.png` nesta ordem: `<pasta_do_executável>/textures/`, `res://textures/` (disco), `user://textures/`, `ResourceLoader` e fallback procedural `16×16` em memória; qualquer PNG do usuário substitui os padrão sem recompilar.
17. **Persistência (`user://settings.cfg`):** `SimulatorSettings` salva escala (`1×1`/`2×2`), tamanho da lâmpada (`8..32`), grade, brilho, visibilidade do buffer, clock (`0,142857..2000 Hz`), variante, modo teclado e estado do painel de trace.

## Decisões de implementação do M4 (Inspetor, Trace CSV e Datapath)

18. **Desempenho em execução contínua:** durante `Executar`, apenas a aba central ativa é atualizada por lote de quadro (para não degradar o clock de até 2000 Hz); ao pausar, dar `Passo`, reiniciar ou trocar de aba, todas as abas são atualizadas.
19. **Modo bancada e edição direta:** o modo bancada de `CFG` (agora os 8 bits, o 7 inclusive; antes o bit 7 era bloqueado) só pode ser editado com a CPU pausada; edições por duplo clique na RAM escrevem diretamente na célula via `WwpuCpu.WriteRam`.
20. **Exportação CSV e `Estado completo`:** a exportação do trace gera CSV RFC 4180 das até 1000 linhas do buffer circular; `Estado completo` copia os valores atuais (dec/hex/bin/status) em TSV para a área de transferência via `DisplayServer.ClipboardSet`.

## Decisões de implementação do M5 (GPU 4BAGP)

21. **Tabela `gpu_commands.json` e alias `PNT`:** `GpuCommandTable.LoadFromJson` carrega os códigos editáveis de `godot/gpu_commands.json` (com fallback para os códigos provisórios `1..14` da Tabela 7) e aceita `"PNT"` (das fotos de construção) como alias de `Pnd`.
22. **Comandos de pixel e retorno em `IN 1`:** na variante `CpuVariant.Gpu`, escrever em `OUT 6` dispara sincronamente `Gpu4Bagp.Execute` usando `OUT 2..5 & 0xF` (`x1,x0,y1,y0`). `PXD` escreve `1`/`0` em `IN 1` conforme o pixel `(x0,y0)` do **buffer de vídeo**; fora da variante `Gpu`, `OUT 6` nunca dispara a GPU nem altera `IN 1`.
23. **Stubs de caractere e número (agora só `CHR`, `NMB` e `NMD`; `MBC`, `CCH`, `CCB` e `CNB` foram completados na A16):** registram `IsStub = true` e emitem aviso explícito no `StepTrace` (Apêndice B8), mantendo estado mínimo para atualizar os stubs de display abaixo da grade de lâmpadas até especificação final.

## Decisões de implementação do M6 e M7 (Switch Virtual Network e Acabamento)

24. **Switch virtual da variante `Network` (`VirtualNetworkSwitch`):** implementado em `src/Wwpu.Core/VirtualNetworkSwitch.cs` **fora** de `WwpuCpu` (conforme Anexo A6 / `SPEC §1`), interagindo exclusivamente via `StepTrace` e `SetInput`. Como o relatório técnico (§9.2) declara que o protocolo de pacotes não foi definido no hardware, adota-se protocolo provisório e desacoplado: `OUT 2` = nó destino (`0..N-1` ou `0xFF` broadcast), `OUT 1` = transmite byte, `IN 1` = lê/consome cabeça da fila FIFO RX (até 16 bytes/nó), `IN 2` = status RX (`bit 0=pronto`, `bits 1..2=nó origem`, `bits 4..7=quantidade`). `OUT 6` permanece reservada ao endereço indireto de `STRX`/`LODX`. Na UI, o switch inicia desligado para não sobrescrever `IN 1`/`IN 2` até o usuário ativá-lo na aba `Portas & Perif.`.
25. **Exportação desktop:** `export_presets.cfg` fica fora do controle de versão (`.gitignore`); o modelo `godot/export_presets.cfg.example` e o script `scripts/export_desktop.sh` documentam e automatizam a geração dos pacotes Linux/Windows com `textures/` e `gpu_commands.json` editáveis ao lado do executável.

## Decisões de implementação do ciclo de melhorias (etapas 3 e 4, 12–13/12/2026)

26. **Núcleo × interface (etapa 4a):** toda a lógica de sessão saiu de `godot/` para `Wwpu.Core` (`SimulatorHost`, `NumberFormatter`/`NumberBase`, `ClockScale`, `LampFit`, `GpuCommandTable.LoadFirstExisting`). A UI só desenha. `Main` virou classe parcial (`Main.cs`, `.Layout`, `.Run`, `.Files`) sem mudar comportamento. Motivo: poder testar tudo com xUnit e, no futuro, reaproveitar o núcleo na V1.
27. **`RunBatch` e `StopReason`:** a execução em lote devolve o porquê de parar (`Halted` > `DebugMode` > `Breakpoint` > `CycleLimit`); um breakpoint no PC inicial não interrompe o lote (senão "Executar" não sairia do lugar).
28. **Trace de 1000 linhas:** só as últimas 1000 linhas de um lote viram linhas de UI; "Até HLT/BP" num laço infinito volta em ~0,25 s em vez de ~2 s.
29. **Diagnósticos com coluna e sugestão:** `AssemblyDiagnostic` ganhou `Column`; "Quis dizer 'X'?" usa distância de edição (limite 1 para ≤ 4 letras, senão 2). Clicar no erro leva o cursor ao trecho.
30. **Identidade visual (etapa 4b):** paleta e variações de tema em `UiThemeFactory` (fundo carvão azulado; acento vermelho-redstone `#ff6b5e`; âmbar `#ffb938` só nas lâmpadas). Rótulos em sem-serifa, dados em monoespaçada. Registradores como linhas de 8 lâmpadas ficou **adiado** (aguarda aval).
31. **Janela de referência (`F1`) e `InstructionCatalog`:** a documentação das instruções vive no núcleo (testada), não em texto solto na UI. As entradas `STRX`/`LODX` dizem "Variante Network (rede)".
32. **Acessibilidade verificável:** `check_ui_contrast.gd` lê a paleta do próprio tema (tipo `Palette`) e falha abaixo de 4,5:1 (texto) ou 3:1 (bordas). A moldura decorativa da tela de lâmpadas (1,67:1) está fora do requisito: não é um controle.
33. **Compilador:** só projeto (`docs/COMPILADOR.md`); nada implementado. Decisões que dependem do autor estão listadas lá.

## Decisões do compilador de C e Python (13/12/2026)

34. **Linguagens e tipo:** C e Python para a mesma AST; só `u8` (0..255), aritmética sempre de 8 bits (constantes dobradas com a mesma regra). `int` vira `u8` com aviso.
35. **Comparações por carry:** `a > b` é o carry (`OF`) de `a + ~b` (`NAND; ADD; BRC OF`); igualdade por `SUB` + `ZF`. A técnica antiga do `docs/COMPILADOR.md` (XOR + SUB + PF) foi trocada: o carry do `ADD` é real (A4).
36. **Registradores:** R0 nunca é usado e nenhum modo do `CFG` é ligado sem um `cfg(valor)` explícito. Variáveis mais usadas ficam em R7..; o resto na RAM. Com `cfg` do modo 6 (SafeMode) somas, `*` e `<<` constantes não são dobradas.
40. **`cfg` em C e Python (13/12/2026, a pedido do autor):** `cfg(valor)` escreve o CFG como a instrução (um imediato de 8 bits; constantes `ZeroReg`, `FlagsLock`, `Debug`, `RomMode`, `IgnoreJMPs`, `RCWCRAM`, `SafeMode`, `Bit7` ligadas por `|`, e que o programa pode redeclarar). Só os bits 0 (ZeroReg), 2 (Debug), 6 (SafeMode) e 7 podem ficar ligados: valor com os bits 1, 3, 4 ou 5 é **erro de compilação** (a mensagem aponta o assembly). No assembly o `CFG` aceita qualquer valor de 0 a 255 (A13). A forma antiga `cfg(modo, estado)` é erro com a explicação. Coberto por `CfgEndToEndTests` e `CfgImmediateTests`.
37. **Funções expandidas no lugar** (sem pilha, sem recursão); divisão por zero em tempo de execução dá `/` = 255 e `%` = dividendo (a máquina não tem trap); divisor constante zero é erro.
38. **Vetor com índice variável:** cadeia de comparações (4 instruções/elemento) em Normal/GPU; `OUT 6` + `STRX`/`LODX` na Network. Índice fora do vetor é indefinido (cai no último elemento).
39. **Interface:** o `AssemblyResult` que a interface vê tem `AddressToLine`/`LineToAddress` em linhas do código-fonte (`ProgramBuilder`); o assembly gerado fica em `SimulatorHost.GeneratedAssembly`.

## Revisão do PR #2 do Codex (14/12/2026)

41. **Debug vale para lotes:** com o modo `Debug` ligado, "Executar N" e "Até HLT/BP" não executam nada e avisam; só o `Passo` avança (SPEC §4). Um lote que liga o Debug para logo depois da instrução que o ligou. Antes o lote ainda rodava uma instrução e "Executar N" ignorava o modo.
42. **`.hex` aberto tem mapa linha↔endereço:** o editor mostra a desmontagem (uma linha por palavra), então `SimulatorHost.GetSourceLine`/`GetProgramAddress` mapeiam `endereço + 1` ↔ linha; programa montado ou compilado tem precedência. Um `.hex` inválido não troca o programa nem o mapa.
43. **Endereços não têm sinal:** `NumberFormatter.FormatAddress` segue a base escolhida (binário incluso), mas "Com sinal" mostra o decimal (255 nunca vira -1). Vale para a coluna "End." da PM e para o PC do inspetor.
44. **Arquivos que abrem como programa:** só `.asm .as .c .h .py .hex` (os filtros do diálogo Abrir). Outro tipo arrastado é recusado com aviso: virar "arquivo corrente" o deixaria à mercê do Ctrl+S.
45. **Papéis `[Ra][Rb][Rd]`** vêm do que a instrução realmente leu/escreveu (`RegisterRoles`, no Core); `STRX`/`LODX` fora da Network e opcodes indefinidos (executam como NOP) não marcam registrador.
46. **Não portado do PR:** o switch virtual da rede e tudo que dependia dele (A8/P5). Registro completo em `docs/REVISAO_EXECUCAO.md`.
47. **Janela ou tela cheia (14/12/2026, a pedido do autor):** `F11` e a caixa "Tela cheia (F11)" usam `Window.Mode` (`Fullscreen`, sem borda, cobrindo o monitor; ao sair o Godot devolve o tamanho e a posição anteriores). Preferência em `user://settings.cfg` (`ui/fullscreen`), aplicada na abertura.

## Decisões do autor (12/12/2026) — normativas

| # | Decisão | Substitui |
|---|---|---|
| A1 | Palavra de 16 bits (bit 0 = LSB): opcode `[4:0]`; A/porta/flag/modo `[7:5]`; B `[10:8]`; escrita D `[13:11]`; imediato, alvo do PC e endereço da RAM `[15:8]`. Bits não usados são ignorados e gravados como 0. | B1 |
| A2 | BRC: `1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF`; `0` e `7` nunca desviam. | B2, #13 |
| A3 | `NF = PF AND NOT OF` (MSB e não carry out). | B4 |
| A4 | 9º bit sempre ligado em `SUB`, `SUI`, `NAND`, `NOR` e `XNOR`. | B4 |
| A5 | `SafeMode` satura em 255 só o carry real de `ADD`/`ADI` (P1); nas demais o 9º bit é sempre 1 e o byte não satura. Opção `SafeModeSaturatesSubtractionBorrow` removida. | B6 |
| A6 | `ZeroReg` desligado: `R0` captura todo resultado escrito no banco de registradores. Ligado: `R0` bloqueado em hardware (não lê, não escreve, não captura). Opção `R0LatchesResult` removida. | B5, #7 |
| A7 | Assembly na ordem dos campos: `OUT porta, Rb`, `IN porta, Rd`, `BRC flag, alvo`, `JMP alvo`. Separador vírgula ou espaço; `R7` ou só `7` em `IN`/`OUT` (P3, P4). | M2 (#12, #13) |
| A8 | Rede conforme o documento oficial (`OUT 1` controle, `OUT 2` dado, `OUT 3` IP, `OUT 6` índice, `IN 1` usuário, `IN 2` rede; `255` em `OUT 1` limpa `IN 1` e `IN 2`; mensagem de até 16 bytes terminada em 250). Sem simulação de entrega de pacotes (P5). `VirtualNetworkSwitch`, eco, loopback e o exemplo 08 removidos. | #24 |
| A9 | ~~`CFG`: modo em `[7:5]`, estado em `[8]` (P6).~~ **Substituída pela A13.** | B1 (CFG) |
| A10 | RAM de 128 endereços = 7 bits (`[14:8]`); indireto mascara com `& 0x7F`. | B10 |
| A11 | Confirmados como estão (P7): Reset zera tudo menos a PM; HLT mantém o PC e só Reset retoma; `RomMode` vence `RCWCRAM`; PF/ZF olham o resultado bruto antes de saturar; opcodes 23–31 e `STRX`/`LODX` fora da Network agem como NOP com aviso. | — |
| A12 | Códigos provisórios 1..14 da GPU mantidos (P8). `DEC` não existe no ISA (P2). | B8 |
| A13 | **`CFG` é um imediato de 8 bits** (13/12/2026, o autor corrigiu a A9): o imediato fica em `[15:8]`, cada bit liga (`1`) ou desliga (`0`) o modo do bit correspondente e o valor **substitui** o CFG inteiro; `CFG 0` desliga todos. Os 8 bits existem (o 7 não tem função definida, mas é guardado). No assembly: número, `.define` ou nomes ligados por `|`. | A9, P6 |
| A14 | **Memória de programa sem limite (14/12/2026):** a PM deixa de ter o limite de 256 palavras: cresce em páginas de 256 até 65.536 palavras (PC de 16 bits). Como `JMP`/`BRC` têm alvo de 8 bits, nasce a instrução **`PAGE imm`** (opcode `10111`, extensão do simulador): o imediato é o byte alto dos alvos seguintes (`PC ← (PG << 8) \| alvo`). O montador insere um `PAGE` antes de cada `JMP`/`BRC` **só** quando o programa passa de 256 palavras (até 256 tudo fica idêntico); um `PAGE` escrito à mão logo antes de um salto dispensa o automático (a desmontagem de um `.hex` grande remonta igual). A PM de 256 palavras continua dando a volta em 255 → 0. | A11 (opcodes 23–31) |
| A15 | **RAM selecionável (14/12/2026):** a RAM tem 128 bytes (padrão da WWPU Mini) ou, a escolha do usuário, 256 B, 1 KB, 4 KB ou 64 KB. O campo de endereço direto de `STR`/`LOD` passa a ter 8 bits `[15:8]` e nasce **`BANK imm`** (opcode `11000`, extensão do simulador) escolhendo o banco de 256 bytes. Endereço efetivo `((banco << 8) \| a8) & (RAM − 1)` para direto e indireto; com 128 bytes isso reproduz o comportamento original (bit 15 ignorado, indireto mascarado com `0x7F`). Opcodes 25–31 seguem como NOP com aviso. | A10 |
| A16 | **GPU: operandos e buffers (14/12/2026, autor):** são 14 instruções e três operandos generalizados cujo alvo é dado pela instrução: **Clear** (prefixo C), **Move Buffer** (prefixo M, buffer → display) e **Display**. Sem prefixo C nem M a instrução escreve no buffer (`DRW`, `PND`, `CHR`); o display de número é o único sem buffer (`NMB` direto, `CNB`, `NMD`). `DRW` desenha com Bresenham e `MBS` puxa o buffer de vídeo para a tela. Implementado em `GpuCommandCatalog` (papel de cada instrução, mostrado no painel Portas e na F1). Continuam abertos os códigos binários (1..14 provisórios) e o formato dos operandos de `CHR`, `NMB` e `NMD`. | B8 |
| A17 | **GPU no compilador e formato provisório de `CHR` (14/12/2026):** a pedido do autor, o compilador de C e Python ganha `print`/`puts`/`printf`, `number`, `pixel`, `line`, `show`, `clear` e `read_pixel` (só na variante GPU; função do programa com o mesmo nome vale no lugar). Para o `print("Hello, World!")` mostrar texto, o operando de `CHR` passou do provisório "nibbles `x0,y0` em hexa" para **ASCII em `(x1 << 4) \| x0`** (o mesmo par do `NMB`). **Provisório: o autor ainda não definiu os campos reais de `CHR`/`NMB`/`NMD`**; quando definir, só mudam `Gpu4Bagp` (casos `Chr`/`Nmb`/`Nmd`) e `CodeGen.GenPrint`/`GenNumber`. | B8 |
