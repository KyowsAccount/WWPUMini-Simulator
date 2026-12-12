# Auditoria inicial — 12/12/2026

Base: `abe3787`. Somente leitura: nenhum código foi alterado.

**Como foi feita.** Leitura do núcleo (`src/Wwpu.Core`) e da UI (`godot/Scripts`). Rodei 209 testes, que passam. Rodei também um probe descartável (fora do repositório) que confronta o núcleo com as suas respostas, e abri o app numa tela virtual em 1024×768, 1280×720, 1366×768 e 1920×1080. Usei Graphify (índice em `cda01c3`) para o impacto da troca de codificação, a sua planilha ISA (abas ISA, Flags, CFG, Hardware) e a referência do BatPU-2 (Parallel).

**Alvo já decidido por você** (não é dúvida): palavra de 16 bits com opcode [4:0], A/porta/flag [7:5], B [10:8], escrita [13:11] e imediato/alvo/RAM [15:8]; BRC 1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF; NF = MSB AND NOT 9º bit; 9º bit sempre 1 em SUB/SUI/NAND/NOR/XNOR; R0 captura tudo com ZeroReg desligado; assembly na ordem dos campos; rede conforme o documento oficial; RAM de 7 bits.

## A. Fidelidade ao hardware (calcula ou executa diferente do alvo)

**A1 — Crítico — Codificação da palavra.** `Isa.cs:108-109` (opcode em [15:11], A em [10:8], B em [7:5], D em [4:2]), `Isa.cs:145` (`Decode`) e os `Encode*`. Todo o resto consome isso: `Disassembler`, `Assembler`, `WwpuCpu.Step`.
- *Reproduzir:* `ADD R1,R2,R3` gera `0x094C` e deveria ser `0x1A21`. `LDI R1,127` gera `0x897F` e deveria ser `0x7F31`.
- *Correção:* layout por constantes de campo em `Isa.cs`. A UI passa a ler a descrição dos campos do núcleo, em vez de fatiar bits.
- *Impacto (Graphify):* `Isa.cs`, `Disassembler.cs`, `WwpuCpu.Step`, `CpuRegsInspectorTab.cs:446` e `DatapathPanel._Draw`. Testes com palavras fixas: `AssemblerTests.cs:73`, `DisassemblerAndHexTests.cs:110`, `IsaTests.cs`. Os exemplos e os `.hex` salvos mudam de palavra.

**A2 — Crítico — Códigos do BRC trocados.** `Isa.cs:63`, `CpuFlags.cs:11`, `Assembler.cs:60`, `Disassembler.cs:45`.
- *Reproduzir:* hoje PF=5, NF=6, !OF=2, OF=1. O alvo é PF=1, NF=2, !OF=5, OF=6. ZF=3 e !ZF=4 já batem.
- *Correção:* trocar o enum. Atualizar os testes `Brc_SelectorMapping` e `Brc_ReservedSelectorsNeverBranch`.

**A3 — Crítico — NF errada.** `Alu.cs:43` calcula `NF = !PF`.
- *Reproduzir:* `0+0` dá NF=1 (alvo 0). `127+1` dá NF=0 (alvo 1). `128|0` dá NF=0 (alvo 1).
- *Correção:* `ComputeFlags(q)` passa a calcular `NF = MSB AND NOT q8`.

**A4 — Crítico — 9º bit em SUB/SUI/NAND/NOR/XNOR.** `Alu.cs:15` usa o borrow (`(a−b)&0x1FF`) e `Alu.cs:19-21` deixam q8=0 nas lógicas.
- *Reproduzir:* `5−3` dá OF=0 (alvo 1). `NAND 255,255` dá OF=0 (alvo 1). `NOR 0,0` e `XNOR 5,5` dão OF=0 (alvo 1).
- *Correção:* `q = 0x100 | r` nessas cinco operações. Consequência: NF fica sempre 0 depois delas.
- *Efeitos que precisam da sua decisão:* **P1**. O `DEC` que você citou não existe no ISA (**P2**).

**A5 — Alto — R0 não captura o resultado.** `WwpuCpu.cs:426` só copia para R0 se `SimulatorOptions.R0LatchesResult` (`SimulatorOptions.cs:35`) estiver ligado, e o padrão é `false`.
- *Reproduzir:* `LDI R1,5` deixa R0=0 (alvo 5).
- *Correção:* com ZeroReg desligado, toda escrita no banco também vai para R0 (ALU, ADI/SUI, LDI, LOD, LODX, IN e MOV). Com ZeroReg ligado, R0 já fica bloqueado: lê 0 e a escrita é ignorada. Remover a opção, que vira regra.
- *Afeta:* o teste `R0LatchesResult_…`, o exemplo 04 (que depende de R0=9) e `DECISOES.md` #7.

**A6 — Alto — Sintaxe do assembly.** `Assembler.cs:407` (IN), `:422` (OUT), `:466` (BRC), `:60` (nomes de flag).
- *Reproduzir:* `OUT 1 7` dá "espera 2 operandos, recebeu 1". `OUT 1, R7` dá "Registrador inválido: '1'". `BRC 3 127` dá erro, e `BRC 3, 127` dá "Condição BRC inválida: '3'". `IN R2, 1` é aceito (ordem antiga).
- *Correção:* aceitar na ordem dos campos (`OUT io regB`, `IN io regD`, `BRC flag addr`), com flag por nome ou número. O `Disassembler` usa a mesma ordem. Reescrever os exemplos 01–08. Dúvidas em **P3** e **P4**.

**A7 — Alto — Rede (variante Network).** `VirtualNetworkSwitch.cs:19` usa um protocolo inventado (OUT1=transmite, OUT2=destino, IN1=RX, IN2=status; `DECISOES.md` #24). O documento oficial é outro: saída 1 controle, 2 dado de rede, 3 IP, 6 índice; entrada 1 usuário, 2 rede; 255 na saída 1 limpa as entradas; mensagem de até 16 bytes terminada em 250.
- *Afeta:* o painel Rede (`PortsPeripheralsTab.cs`), os exemplos 07 e 08 e os 6 testes de `VirtualNetworkSwitchTests`.
- *Correção:* refazer conforme o oficial. O que a "rede" responde não está definido no hardware (relatório §9.2): **P5**.

**A8 — Médio — CFG na instrução.** `Isa.cs:219` codifica modo em [10:8] e estado em [0]. No novo layout o modo vai para [7:5], e falta definir onde fica o estado: **P6**.

**A9 — Baixo — Documentação normativa velha.** `SPEC.md`, `DECISOES.md` e o README descrevem NF=!PF, o BRC antigo, o R0 sem captura e o protocolo de rede inventado. O README ainda diz 204 testes (hoje são 209). Atualizo junto com cada correção.

**Itens em aberto: o que o código faz hoje (confirmar em P7).**

| Item | Hoje | Onde |
|---|---|---|
| Reset | zera PC, R0–R7, RAM, flags, CFG, portas e GPU; mantém a memória de programa | `WwpuCpu.cs:61` |
| Depois do HLT | o PC fica no HLT; `Step` vira no-op com aviso; só Reset volta; o botão Executar avisa | `WwpuCpu.cs:344` |
| RAM 128–255 | direta: o assembler recusa (7 bits). Indireta: máscara `& 0x7F` | `Assembler.cs`, `SimulatorOptions.cs:45` |
| RomMode + RCWCRAM | RomMode vence: escrita bloqueada e leitura devolve 0 | `WwpuCpu.cs` (`RamWrite`) |
| PF/ZF com SafeMode | olham o resultado bruto, antes de saturar | `WwpuCpu.cs:388` |
| Opcodes 23–31 e 21/22 fora da Network | viram NOP com aviso no trace | `WwpuCpu.cs` (`Execute`) |

## B. O que já está correto (probe e testes)
- Os opcodes 0–22 batem com a tabela. ADD/ADI seguem o carry (`127+1`, `255+1`, `250+10`, `200+0` conferem).
- Só as 10 instruções de ALU alteram flags. FlagsLock, IgnoreJMPs, RomMode e RCWCRAM (leitura 0 sem apagar a célula) funcionam.
- ZeroReg lê 0 e ignora a escrita, preservando o byte guardado.
- A porta de IN/OUT vem do campo da instrução, e portas inválidas geram aviso.
- O PC dá a volta em 255→0. A GPU respeita o mapa OUT2..5 e OUT6 como comando, e o Bresenham está correto.

## C. Montador
- **C1 — Médio:** o diagnóstico traz só a linha, sem coluna nem sugestão ("quis dizer…?"). Os erros só aparecem ao montar com F5. A referência (BatPU web) tem um painel "Problems (N)" ao vivo. Proponho coluna, sugestão e montagem ao digitar.
- **C2 — Baixo:** abrir `.hex` troca o texto do editor pela desmontagem e perde rótulos e comentários.
- **C3 — Baixo:** o comentário só vale com `;` (o BatPU usa `//`). É recurso novo, então só sugiro.

## D. Interface
**D1 — Alto — Janela cortada (o problema que você relatou).** Reproduzido nas 4 resoluções: o painel do editor, o rótulo "Efetivo" e o botão "Exportar" ficam cortados à direita. O corte é igual em 1024×768 e em 1920×1080, então não depende da resolução.
- *Causa:* o layout pede cerca de 1480 px lógicos (lâmpadas 420 + aba Datapath 680, em `DatapathPanel.cs:22`, + editor 340 + margens), e a base do `project.godot:22-23` é 1280×720 (`canvas_items`/`expand`). A raiz da UI não rola. O commit `502cb44` só dimensionou a janela, e o conteúdo continua maior que a base lógica.
- *Correção:* envolver a raiz em `ScrollContainer` (rolagem quando o mínimo passa da janela), reduzir os mínimos (o Datapath ganha rolagem própria) e testar nas 4 resoluções com Ctrl +/−.
- *Capturas:* `/tmp/claude-0/s/318994540742/scratchpad/shots/screen_1024x768.png` e `/tmp/claude-0/s/318994540742/scratchpad/shots/screen_1920x1080.png`.

**D2 — Médio — Tela 16×16 não cabe inteira.** Em 1366×768 e 1920×1080 aparecem só cerca de 10 linhas, com barra de rolagem. O tamanho de 24 px deveria se ajustar ao espaço disponível.

**D3 — Médio — Ctrl+S só monta.** `Main.cs:665` não salva quando ainda não há arquivo. É uma surpresa, porque o texto do editor sugere "salvar".

**D4 — Médio — Breakpoint só na aba PM.** Não dá para marcar na linha do editor nem "executar até o cursor".

**D5 — Baixo — Layout fixo na UI.** A legenda `[15:11]=opcode…` (`CpuRegsInspectorTab.cs:102`) e `FormatColoredInstructionBits` (`:446`) ficam erradas após A1. Passam a vir do núcleo.

**D6 — Baixo — Caminho absoluto no painel da tela.** O rótulo "PNG (/home/…/lamp_off.png)" (`LampTextureProvider.cs:22`) mostra o caminho completo.

**D7 — Baixo — Teclado em IN 2 na Network.** O mapeamento WASD→IN 2 conflita com "entrada 2 = rede" do documento oficial. Proponho um aviso na UI.

**D8 — Visual.** Já existe o tema grafite com âmbar e foco visível. Falta a identidade no estilo BatPU-2 (etapa 4). Hoje o display de caracteres e o de 7 segmentos são "stub".

## E. Estrutura do código
- **E1 — Médio:** `Main.cs` tem 856 linhas, com UI, fluxo de execução, arquivos e atalhos. O `SimulatorHost.cs` (487 linhas) vive no projeto Godot, mas é lógica testável: traces, breakpoints, histórico de OUT, montagem e carga. Proponho movê-lo para o núcleo (uma sessão de simulação) e testá-lo sem Godot.
- **E2 — Médio:** o conhecimento do layout da instrução está duplicado em `Isa.cs`, `CpuRegsInspectorTab`, `NumberBase` e `DatapathPanel` (Graphify).
- **E3 — Baixo:** `SimulatorOptions` guarda 6 hipóteses em aberto. As que você decidiu viram regra e saem (`R0LatchesResult` e as ligadas ao SafeMode, conforme P1), para não deixar ramos mortos.
- **E4 — Médio:** o workflow só roda em tag ou manual, sem CI de testes em push. Sugiro adicionar `dotnet test` em push (ferramenta nova, aguardo seu ok).
- **E5 — Baixo:** o `.gitignore` não cobre `.uid` e `.import`, que o Godot gera ao abrir o projeto (a partir do 4.4 recomenda versionar o `.uid`). Preciso da sua decisão.
- **E6 — Médio:** os testes não têm uma matriz "um por instrução, por flag e por modo". Ao trocar a semântica, cerca de 25 testes que encodam o comportamento antigo mudam (BRC, NF, subtração, lógicas, R0, codificação, rede e exemplos 04/07/08). A UI não tem teste algum.
- **E7 — Baixo:** `AGENTS.md` ainda descreve o fluxo antigo (marcos M0–M8, "Carbon High"/"Hydrogen") e discorda do `CLAUDE.md`. Consolidar.

## F. Perguntas (a recomendação vem primeiro; "ok" aceita todas)
- **P1 — SafeMode × 9º bit sempre 1.** Como o SafeMode satura quando o 9º bit é 1, todo SUB/SUI/NAND/NOR/XNOR sairia 255. *Recomendo:* saturar só ADD/ADI com carry real; nas demais, manter o byte e deixar o 9º bit só como flag. *Alternativa:* saturar tudo.
- **P2 — `DEC`.** Não existe no ISA de 20 instruções. *Recomendo:* ignorar por ora. Se quiser, vira pseudo-instrução `DEC Ra` = `SUI Ra, 1` só no montador (recurso novo: sugiro e espero).
- **P3 — Separador e registrador.** *Recomendo:* aceitar vírgula ou espaço (`OUT 1 7` e `OUT 1, R7`), e registrador como `R7` ou só `7` apenas onde cabe só registrador (`OUT`, `IN`).
- **P4 — `IN`.** *Recomendo:* `IN io, Rd` (porta primeiro, depois o registrador de escrita, como `OUT io, Rb`).
- **P5 — Rede.** O hardware não define o que a rede responde. *Recomendo:* implementar só as portas oficiais, com um painel que registra as escritas (saída 1/2/3/6) e o "255 limpa entradas", sem simular entrega de pacotes. O switch inventado, o eco e o loopback saem.
- **P6 — CFG na instrução.** *Recomendo:* modo em [7:5] e estado em [8], com `CFG modo, estado` igual ao de hoje. *Alternativa:* byte imediato em [15:8] com um bit por modo.
- **P7 — Itens em aberto da tabela da seção A.** *Recomendo:* manter como estão hoje.
- **P8 — Códigos da GPU.** *Recomendo:* manter os códigos provisórios 1..14 do `gpu_commands.json`.
- **P9 — Ordem.** *Recomendo:* corrigir a tela primeiro (commit pequeno e independente), depois A1–A8.
