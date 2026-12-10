PROMPT MESTRE: Simulador da WWPU Mini (Godot 4 .NET, C#)

Para o agente: leia este arquivo inteiro uma única vez, na primeira conversa (marco M0). Nas conversas seguintes leia só AGENTS.md e docs/HANDOFF.md, e volte a este arquivo apenas se precisar de um detalhe específico.

1. Objetivo

Construir um simulador completo e bem documentado da CPU WWPU Mini (8 bits, Harvard, sem pipeline) em Godot 4.x (versão .NET) com C#, com a cara de um bom projeto de arquitetura de computadores: o usuário escreve assembly, monta, carrega e executa, e enxerga tudo o que a máquina faz (tela de lâmpadas, flags, registradores, RAM, memória de programa, portas e datapath).

Referência de interface: o emulador do BatPU-2 do mattbatwings, feito por AdoHTQ (Batpu2-VM, licença MIT, projeto Godot com .NET). Do BatPU-2 e desse emulador se sabe: tela de lâmpadas 32×32, display de caracteres, display de número, controlador com teclado (WASD, T, Y, J, K), arrastar um .as para carregar e Ctrl+S ou F5 para salvar, montar e carregar. O código e as texturas dele não foram inspecionados: não copie nada, crie todos os assets e o código do zero.

2. Regras de arquitetura e de trabalho
Fonte da verdade: docs/WWPU_Mini_Technical_Report.pdf (v1.0, 16/11/2026). A planilha docs/WWPU_Mini_ISA_antiga.xlsx está desatualizada (nela o ADD aparece em 00000, o que está errado).
No M0, leia o PDF uma vez e produza docs/SPEC.md: um resumo compacto (no máximo 250 linhas) com tudo que o simulador precisa (este arquivo, anexo A, mais os fatos do relatório). Daí em diante todos os agentes leem o SPEC.md, não o PDF, e só consultam a seção do PDF quando houver dúvida.
Onde o relatório diz que algo está em aberto (Apêndice B), não invente em silêncio: implemente a hipótese indicada no anexo A, isole-a em uma constante ou opção de configuração e registre em docs/DECISOES.md (o que está em aberto, o que foi assumido, onde mudar).
Estrutura da solução: Wwpu.Core (biblioteca de classes C# pura, sem referência ao Godot, determinística), Wwpu.Tests (xUnit) e o projeto Godot, que referencia o Wwpu.Core. Use a versão do .NET que o Godot instalado exigir. Nullable ligado, tipos explícitos, sem addons.
O núcleo expõe Step(), que executa uma instrução e devolve um StepTrace (registro imutável) com tudo que mudou: PC antes e depois, palavra da instrução, campos decodificados, entradas A e B da ALU, resultado bruto de 9 bits, byte gravado, destino, flags antes e depois, acessos à RAM, portas lidas e escritas, comandos da GPU. A interface, o log e o datapath usam só esse StepTrace; nenhuma lógica da CPU vive na interface.
Não invente funcionalidades fora deste arquivo. Se algo estiver ambíguo e o custo de errar for baixo, escolha, registre em DECISOES.md e siga em frente.
3. Interface
3.1 Janela

Barra de controle no topo; tela de lâmpadas à esquerda; estado da CPU ao centro; editor de código à direita; log de execução (trace) recolhível embaixo. Tema escuro, fonte monoespaçada, textos em português.

3.2 Grade de lâmpadas (o elemento principal)
A tela lógica da GPU tem 16×16 pixels. Mostre a TELA e, num painel recolhível ao lado, o BUFFER DE VÍDEO (mesma grade, menor), com rótulos. Abaixo, o display de caracteres e o display de número (em 7 segmentos), como stubs enquanto a GPU não estiver completa.
Escala de pixel selecionável, trocável em tempo real:
1×1: cada pixel lógico é uma lâmpada (16×16 lâmpadas).
2×2: cada pixel lógico é um bloco de 2×2 lâmpadas (32×32 lâmpadas), como nos displays reais de Minecraft.
Slider de zoom separado, com o tamanho da lâmpada em pixels inteiros (múltiplos de 8, de 8 a 32). Lembre as escolhas em user://settings.cfg.
Textura no estilo da lâmpada de redstone do Minecraft, mas com arte original em pixel art 16×16 (nada extraído do jogo): apagada = marrom-acinzentado escuro, bordas e miolo sombreados; acesa = amarelo-alaranjado quente, miolo claro e halo suave. Gere textures/lamp_off.png e textures/lamp_on.png por um script do próprio projeto (ou com Image em tempo de execução). Use TextureFilter.Nearest. Se o usuário colocar PNGs próprios com esses nomes na pasta, use os dele.
Implementação: um único controle que desenha a grade em _Draw() e só pede redesenho quando a tela muda. Opções: linhas entre lâmpadas ligável/desligável e brilho (bloom) ligável.
3.3 Painéis de estado (centro)

Em abas ou seções recolhíveis. Tudo atualiza a cada passo e destaca o que mudou (verde = escrito, azul = lido). Um seletor global de base (decimal, hex, binário, com sinal) vale para todos os painéis.

Flags: OF, !OF, ZF, !ZF, PF e NF como LEDs com valor 0/1, mais o "último resultado da ALU" (A, B, q em 9 bits binários, r, destino) e um aviso quando FlagsLock estiver ligado.
Registradores: R0 a R7, com marcas indicando qual foi Ra, Rb e Rd na última instrução e o estado do R0 (normal ou ZeroReg).
CPU interna: PC, palavra de 16 bits da instrução atual em binário com os campos coloridos, mnemônico decodificado, estado de halt, contador de ciclos e de instruções, clock efetivo em Hz.
CFG: os 8 bits com nome. Só leitura durante a execução; um "modo bancada" opcional permite editar à mão.
RAM: grade 16×8 (128 bytes) em hex, com endereço, coluna ASCII, último acesso destacado, edição por duplo clique, busca por endereço.
Memória de programa: os 256 endereços com palavra em hex e desmontagem, linha atual destacada, breakpoints por clique e ligação endereço ↔ linha do código-fonte.
Portas: IN 1–5 editáveis (campo numérico e 8 chaves de bit), OUT 1–6 com valor atual e histórico das últimas escritas.
GPU: x0, y0, x1, y1, comando atual, retorno em IN 1 e os buffers.
Rede (só na variante Network): índice de RAM em OUT 6 e o que mais existir.
Estado completo: uma aba com todos os elementos de estado acima numa única tabela (nome, valor em dec/hex/bin, mudou ou não), com botão de copiar como texto. Serve para depurar e para documentar.
Trace: uma linha por instrução (ciclo, PC, palavra, mnemônico, alterações), em buffer circular de 1000 linhas, com exportação em CSV.
3.4 Datapath

Uma aba com o diagrama conceitual da CPU (blocos da Figura 1 do relatório: PC, memória de programa, decodificador, banco de registradores, ALU, status/CFG, RAM, portas de E/S e 4BAGP, ligados por setas). A cada passo, destaque os blocos e caminhos usados e mostre os valores nos barramentos (endereço, instrução, A, B, resultado, nono bit). Marque no desenho que ele é conceitual, como diz o relatório.

3.5 Controles

Run/Pause (Espaço), Step (F10), Executar N ciclos, Executar até HLT ou breakpoint, Reset (Ctrl+R), slider de velocidade em escala logarítmica de 0,14 Hz a 2000 Hz com botão "Tempo real (7 s)", Montar + Carregar (Ctrl+S ou F5), arrastar e soltar .asm ou .hex, abrir e salvar, seletor de variante (Normal, GPU, Network), seletor de escala de pixel. Opcional: teclado → IN 2 quando o editor não tem foco.

3.6 Editor

CodeEdit com realce de sintaxe, números de linha, marcadores de erro do assembler e a linha do PC atual destacada.

4. Marcos e modelos (Antigravity)

Em cada marco, abra uma conversa nova, escolha os modelos indicados e, ao final, o agente deve escrever docs/HANDOFF.md e imprimir uma linha PRÓXIMO: <planejador> + <executor>, conversa nova para o usuário trocar o modelo. No seletor de modelo: Orchestrator, e dentro dele o planejador e o executor.

Marco	Entrega	Planejador	Executor
M0 Base	solução, AGENTS.md (máx. 60 linhas), docs/SPEC.md, DECISOES.md, README.md, estrutura de pastas	sem orquestrador	Gemini 4 Hydrogen, Medium
M1 Núcleo	Wwpu.Core: ISA, ALU, flags, CFG, RAM, portas, StepTrace, e testes do anexo A7	Claude Opus 5.5 (thinking), nível Médio (se o seletor mostrar níveis)	Claude Sonnet 5.5
M2 Assembler	assembler, desmontador, carregador de .hex, testes de montagem	Gemini 4 Carbon, High	Claude Sonnet 5.5
M2R Auditoria	revisão somente leitura do núcleo e do assembler contra o SPEC.md, com lista de divergências em docs/AUDITORIA_M2.md	Claude Opus 5.5 sozinho, sem orquestrador, sem editar código	n/a
M3 Interface base	layout, editor, grade de lâmpadas (1×1 e 2×2, texturas), controles	Carbon, High	Gemini 4 Hydrogen
M4 Inspetor	todos os painéis da seção 3.3, trace, datapath	Carbon, High	Hydrogen (datapath: Gemini 4 Neon)
M5 GPU	comandos de pixel, buffers, Bresenham, retorno por PXD	Carbon, High	Hydrogen
M6 Network (opcional)	STRX/LODX e switch virtual	Carbon, High	Hydrogen
M7 Acabamento	exemplos em examples/, README final, exportação para desktop	sem orquestrador	Hydrogen, Medium
M8 Auditoria final	verificação somente leitura do projeto contra este arquivo e a tabela de testes, relatório em docs/AUDITORIA_FINAL.md	Claude Opus 5.5 sozinho	n/a
Bug que travou: depois de 3 tentativas sem sucesso, pare e escreva o problema em docs/BUG.md. O usuário abre uma conversa com Gemini 4 Neon em Extra, sozinho, só com esse arquivo.
Cotas: os modelos Gemini dividem uma cota e os Claude têm outra. Os Claude ficam com o núcleo (M1, M2) e as auditorias (M2R, M8), onde o erro custa mais.
5. Economia de tokens (valem para todos os marcos)
Uma conversa por marco, sempre nova. O estado vai no docs/HANDOFF.md (no máximo 40 linhas: o que está pronto, decisões tomadas, arquivos principais, próximo passo). A primeira mensagem de cada conversa é: "Leia AGENTS.md e docs/HANDOFF.md e execute o marco M#".
Nunca releia o PDF. Use docs/SPEC.md e, se precisar de um detalhe, leia só a seção citada.
Plano curto e aprovado antes de codar: no máximo 15 linhas, com os arquivos que serão tocados. O planejador não escreve código, só planeja e revisa.
Leia somente os arquivos da tarefa, por caminho. Não "explore o repositório inteiro" e não despeje arquivos grandes no chat.
Edite com trechos e diffs. Não reimprima arquivos inteiros depois de editar.
Rode os testes com saída enxuta (dotnet test --nologo -v q) e traga só as falhas, não o log completo.
Uma tarefa por vez, com critério de pronto explícito (os testes do marco passam). Nada de refatoração fora do escopo.
Níveis de raciocínio: Medium por padrão; High só nos planejadores de M1 a M6; Extra só no Neon para bug travado.
Commit ao fim de cada marco, com mensagem curta.
Respostas finais do agente em até 10 linhas: o que foi feito, resultado dos testes, o que ficou em aberto.
6. Critério de pronto

Todos os testes do anexo A7 passam; cada item da seção 3 existe e funciona (incluindo 1×1 e 2×2 e o painel "Estado completo"); README.md explica como abrir, montar, rodar e testar; docs/DECISOES.md lista todas as hipóteses; examples/ tem contador, soma com overflow, loop com BRC, uso de CFG e teste de portas; docs/AUDITORIA_FINAL.md existe e não deixa divergências críticas abertas.

ANEXO A: Especificação técnica da WWPU Mini
A1. A máquina (fatos do relatório)
Dados de 8 bits. 8 registradores R0–R7 de 8 bits, com leitura dupla simulada (2 leituras por ciclo).
Memória de programa (PM): 256 palavras de 16 bits. RAM: 128 bytes. Espaços de endereço separados (Harvard).
PC de 8 bits (dá a volta em 256). Palavra de instrução de 16 bits, com opcode de 5 bits.
Sem pipeline. Clock nominal de ~7 s por ciclo (0,14 Hz).
E/S mapeada em portas: 5 entradas (IN 1–5) e 6 saídas (OUT 1–6), cada uma com dado de 8 bits. Os bancos de entrada e de saída são independentes.
Três variantes selecionáveis na interface: Normal, GPU e Network (seção A6).
A2. ISA (20 instruções principais + NOP)
Opcode	Instrução	Efeito
00000	NOP	nada (fora das 20 principais)
00001	ADD	Rd ← Ra + Rb
00010	SUB	Rd ← Ra − Rb
00011	AND	Rd ← Ra & Rb
00100	OR	Rd ← Ra | Rb
00101	XOR	Rd ← Ra ^ Rb
00110	ADI	Ra ← Ra + imm (Ra é fonte e destino)
00111	SUI	Ra ← Ra − imm (Ra é fonte e destino)
01000	NAND	Rd ← 255 − (Ra & Rb)
01001	NOR	Rd ← 255 − (Ra | Rb)
01010	XNOR	Rd ← 255 − (Ra ^ Rb)
01011	STR	RAM[m] ← Ra
01100	LOD	Ra ← RAM[m]
01101	IN	Rd ← entrada[porta]
01110	OUT	saída[porta] ← Rb
01111	JMP	PC ← alvo
10000	BRC	se condição, PC ← alvo
10001	LDI	Ra ← imm de 8 bits
10010	MOV	Rd ← Ra
10011	HLT	para a execução
10100	CFG	liga/desliga um modo de configuração

Regras:

As operações de 8 bits usam sempre aritmética módulo 256 ((a + b) & 0xFF). Cuidado com o ~ do C#, que promove o byte para int: use (byte)(255 - x) ou & 0xFF. Use byte para registradores e RAM, e int para o resultado bruto de 9 bits da ALU.
Só as 10 instruções ALU (ADD a XNOR, incluindo ADI e SUI) atualizam os flags. Todas as outras preservam os flags.
IN/OUT: o número da porta é o valor do campo seletor de instrução, não o conteúdo do registrador. Em OUT, o campo A vira o número da porta e o Rb fornece o dado. Em IN, o campo A é a porta e o seletor de escrita é o destino.
Opcodes não definidos: tratar como NOP e registrar um aviso no log (hipótese).
A3. Flags (definições do projeto, diferentes das convencionais)

Seja q o resultado bruto de 9 bits da ALU e r = q & 0xFF.

OF = bit 8 de q (nono bit). Não é overflow com sinal: 127 + 1 dá OF = 0.
PF = bit 7 de r (1 para resultados 128–255). Não é "maior que zero" com sinal.
ZF = (r == 0). !ZF e !OF são os complementos.
NF: a definição física não foi estabelecida. Hipótese: NF = !PF, isolado numa única função compute_nf() com comentário TODO.
Para SUB/SUI: hipótese de q = (a − b) & 0x1FF, de modo que o bit 8 indica empréstimo (borrow). Para operações lógicas, OF = 0.

BRC escolhe a condição por um seletor de 3 bits. Hipótese de numeração (a de ZF = 3 é a que o autor já usa; o resto segue a ordem da planilha): 1=OF, 2=!OF, 3=ZF, 4=!ZF, 5=PF, 6=NF. O 7 e o 0 são reservados (nunca desviam). No assembly: OF, NOF, ZF, NZF, PF, NF.

A4. CFG (7 modos; o bit 7 é reservado)

CFG modo, estado, em que cada modo é um bit do vetor de configuração (inicia em 0):

Bit	Modo	Efeito quando ligado
0	ZeroReg	R0 vira fonte de zero: leitura de R0 devolve 0 e escrita em R0 é ignorada. O byte guardado em R0 não é apagado.
1	FlagsLock	as instruções ALU não atualizam os flags guardados
2	Debug	o clock automático para; a CPU só avança pelo botão Step
3	RomMode	escritas na RAM são ignoradas (leituras normais)
4	IgnoreJMPs	JMP e BRC não desviam (o PC segue para o próximo endereço)
5	RCWCRAM	leituras da RAM devolvem 0 e escritas gravam 0 (sem apagar a RAM toda)
6	SafeMode	se OF bruto = 1, o resultado gravado é 255 em vez do valor com wrap

Hipóteses para os pontos em aberto (cada uma numa opção de configuração):

RomMode + RCWCRAM ao mesmo tempo: RomMode bloqueia a escrita e a leitura devolve 0.
SafeMode: flags OF/ZF/PF são calculados a partir do resultado bruto (antes da saturação).
SafeMode em SUB/SUI: seguir o relatório ao pé da letra (se OF = 1, grava 255).
R0: é um registrador comum quando ZeroReg está desligado. Existe uma opção r0_latches_result (padrão desligada): quando ligada, todo resultado escrito num registrador também é copiado em R0. Isso vem de uma anotação antiga do autor e precisa de confirmação.
A5. Codificação das instruções e assembler

O relatório não define o layout de bits (Apêndice B1). Use esta proposta como "codificação do simulador" e centralize tudo em Isa.cs, para poder trocar depois sem mexer no resto:

ALU de 3 registradores: [15:11]=op [10:8]=A [7:5]=B [4:2]=D [1:0]=0
ADI/SUI/LDI: [15:11]=op [10:8]=A [7:0]=imm
STR/LOD: [15:11]=op [10:8]=A [6:0]=endereço da RAM
IN: [15:11]=op [10:8]=porta [4:2]=D e OUT: [15:11]=op [10:8]=porta [7:5]=B
MOV: [15:11]=op [10:8]=A [4:2]=D
JMP: [15:11]=op [7:0]=alvo e BRC: [15:11]=op [10:8]=condição [7:0]=alvo
CFG: [15:11]=op [10:8]=modo [0]=estado

Cada instrução ocupa 1 palavra e leva 1 ciclo (hipótese; o cronograma real é desconhecido).

Assembler (maiúsculas ou minúsculas, ; comentário, rótulo:, números em decimal, 0x.. ou 0b.., .define NOME valor):

LDI R1, 127
LDI R2, 1
ADD R1, R2, R3      ; Ra, Rb, Rd
ADI R1, 10          ; Ra += imm
MOV R3, R4          ; origem, destino
STR R1, [5]         ; RAM[5] = R1
LOD R2, [5]
IN  R1, 3           ; R1 = entrada[3]
OUT R2, 4           ; saída[4] = R2
BRC ZF, fim
JMP loop
CFG SafeMode, 1
HLT

O assembler deve apontar erros com número de linha, resolver rótulos e avisar se o programa passa de 256 palavras. Também exportar a lista de palavras montadas (hex) e permitir carregar uma lista hex.

A6. Variantes
Normal: E/S de uso geral, sem GPU.
GPU (4BAGP, incompleta no hardware original): saída 2 = x1, 3 = x0, 4 = y1, 5 = y0 (4 bits úteis cada, valor & 0xF), saída 6 = comando da GPU (4 bits). Entrada 1 = retorno da GPU. Coordenadas de 0 a 15 (grade 16×16). Os 14 comandos, na ordem da lista: DRW, CHR, NMB, MBS, MBC, CSC, CSB, CCH, CCB, CNB, PXD, NMD, CEV, PND. Os códigos binários reais não foram definidos: crie uma tabela editável (gpu_commands.json) com códigos provisórios 1 a 14 na ordem da lista e marque como provisória. Hipóteses: o comando dispara ao escrever na saída 6; PND liga o pixel (x0,y0) no buffer de vídeo; DRW desenha uma linha de Bresenham de (x0,y0) a (x1,y1); MBS copia o buffer de vídeo para a tela; CSC limpa a tela; CSB limpa o buffer de vídeo; CEV limpa tudo; PXD devolve na entrada 1 o pixel (x0,y0) do buffer. Os comandos de caractere e de número (CHR, NMB, MBC, CCH, CCB, CNB, NMD) começam como stubs documentados.
Network: adiciona STRX (10101) e LODX (10110), acesso indireto à RAM. Opção indirect_mode: port6 (padrão, o endereço é o último valor escrito na saída 6, como no seu hardware) ou register (como descreve o relatório: RAM[Rj]). Endereços 128–255: mascarar com & 0x7F (hipótese). A rede em si fica fora do núcleo (ver marco M6).
A7. Testes obrigatórios (do relatório)

Todos com SafeMode e FlagsLock desligados, salvo indicação:

Caso	Esperado
127 + 1	R = 128, OF=0, PF=1, ZF=0
255 + 1	R = 0, OF=1, PF=0, ZF=1
250 + 10	R = 4, OF=1, PF=0
200 + 0	R = 200, OF=0, PF=1
250 + 10 com SafeMode	R = 255
FlagsLock: estabelecer flags, travar, fazer outra conta	flags guardados não mudam
RomMode: STR e depois LOD no mesmo endereço	conteúdo anterior preservado
RCWCRAM: ler célula não nula; gravar valor não nulo	leitura devolve 0; grava 0
ZeroReg: LDI R0, 9, ligar ZeroReg, ler R0, desligar ZeroReg, ler R0	primeira leitura = 0; depois de desligar, lê 9 (o byte continuou guardado)
IgnoreJMPs ao redor de JMP/BRC	nenhum desvio acontece
IN/OUT com mesmo seletor	só o banco da direção escolhida é usado
Porta pelo campo do seletor	mudar o conteúdo do registrador de mesmo índice não muda a porta
NAND/NOR/XNOR	resultado de 8 bits (ex.: NAND 0xFF,0xFF = 0x00)
LDI R1,10 e ADI R1,1	R1 = 11
Programa LDI R1,127 / LDI R2,1 / ADD R1,R2,R3 / HLT	R3 = 128, OF=0, PF=1, ZF=0

Observação: Coloque tudo que vc fizer no repositório, caso tenha dúvidas, me pergunte
