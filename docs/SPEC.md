# SPEC — WWPU Mini Simulator (Resumo Normativo)

> Fonte: `WWPU_Mini_Technical_Report.md` (v1.0, 16/11/2026, ZeroFlagged / ORE) + Anexo A + Prompt Mestre. Consulte o relatório apenas se surgir dúvida pontual; todas as hipóteses para pontos em aberto (Apêndice B) estão em `docs/DECISOES.md`.

## 1. Arquitetura e Variantes
- **Baseline:** CPU de 8 bits (`byte`, bits `0..7`), organização Harvard (sem pipeline), 8 registradores gerais `R0..R7` de 8 bits com leitura dupla simulada (Ra e Rb).
- **Memórias:** Memória de programa (PM) `256 × 16 bits` (512 B) e RAM de dados `128 × 8 bits` (128 B), espaços separados. **Extensões do simulador (decisão do autor, 14/12/2026; o padrão não muda):** a PM não tem o limite de 256 palavras (cresce em páginas de 256, até 65.536, com `PAGE`; ver §5) e a RAM tem tamanho escolhido na interface: 128 B (padrão), 256 B, 1 KB, 4 KB ou 64 KB (banco escolhido por `BANK`).
- **PC e Instrução:** PC de 8 bits para programas de até 256 palavras (wrap mod 256: `255 → 0`; com programa maior o PC passa a ter 16 bits e dá a volta no tamanho da PM); palavra de 16 bits com opcode de 5 bits em `[4:0]` (layout do autor, §5).
- **Tempo:** Clock nominal `T_clk ≈ 7 s` (`f_clk ≈ 0,142857 Hz`). Hipótese do simulador: cada instrução ocupa 1 palavra e leva 1 ciclo (`CPI = 1`).
- **E/S mapeada em portas:** 5 entradas (`IN 1..5`, 8 bits) e 6 saídas (`OUT 1..6`, 8 bits), bancos independentes por direção.
- **Variantes (`CpuVariant`):**
  - `Normal`: 20 instruções principais + `NOP`, portas de uso geral.
  - `Gpu`: 20 instruções principais + `NOP` + subsistema 4BAGP mapeado em `OUT 2..6` e `IN 1`.
  - `Network`: 22 instruções principais (`STRX`, `LODX`) + `NOP`. Portas de rede conforme o documento oficial (§7b); o simulador não entrega pacotes (o hardware não definiu isso).

## 2. Conjunto de Instruções (ISA)
| Opcode | Mnemônico | Efeito Lógico | Grupo / Notas |
|---|---|---|---|
| `00000` | `NOP` | Nada | Fora das 20 principais |
| `00001` | `ADD` | `Rd ← Ra + Rb` | ALU (atualiza flags) |
| `00010` | `SUB` | `Rd ← Ra − Rb` | ALU (atualiza flags) |
| `00011` | `AND` | `Rd ← Ra & Rb` | ALU (atualiza flags) |
| `00100` | `OR` | `Rd ← Ra \| Rb` | ALU (atualiza flags) |
| `00101` | `XOR` | `Rd ← Ra ^ Rb` | ALU (atualiza flags) |
| `00110` | `ADI` | `Ra ← Ra + imm` | ALU; campo `A` é fonte e destino |
| `00111` | `SUI` | `Ra ← Ra − imm` | ALU; campo `A` é fonte e destino |
| `01000` | `NAND` | `Rd ← 255 − (Ra & Rb)` | ALU; inversão explícita de 8 bits |
| `01001` | `NOR` | `Rd ← 255 − (Ra \| Rb)` | ALU; inversão explícita de 8 bits |
| `01010` | `XNOR` | `Rd ← 255 − (Ra ^ Rb)` | ALU; inversão explícita de 8 bits |
| `01011` | `STR` | `RAM[m] ← Ra` | Escrita direta na RAM. O campo de endereço tem 8 bits `[15:8]`; endereço efetivo `((banco << 8) \| m) & (RAM − 1)`, que com 128 bytes dá `m ∈ 0..127` (o bit 15 é ignorado) |
| `01100` | `LOD` | `Ra ← RAM[m]` | Leitura direta da RAM (mesmo endereço efetivo) |
| `01101` | `IN` | `Rd ← entrada[porta]` | Campo `A` = porta (`1..5`); `D` = destino |
| `01110` | `OUT` | `saída[porta] ← Rb` | Campo `A` = porta (`1..6`); `Rb` = dado |
| `01111` | `JMP` | `PC ← alvo` | Salto incondicional |
| `10000` | `BRC` | `se cond, PC ← alvo` | Salto condicional pelos flags guardados |
| `10001` | `LDI` | `Ra ← imm` | Carga imediata de 8 bits |
| `10010` | `MOV` | `Rd ← Ra` | Cópia entre registradores |
| `10011` | `HLT` | Para execução | Estado `Halted = true`; preserva flags |
| `10100` | `CFG` | `CFG ← imm8` | O imediato de 8 bits **substitui** o CFG: cada bit `1` liga o modo daquele bit e cada bit `0` o desliga, todos de uma vez |
| `10101` | `STRX` | `RAM[end] ← Ra` | Só variante `Network`; endereço indireto |
| `10110` | `LODX` | `Ra ← RAM[end]` | Só variante `Network`; endereço indireto |
| `10111` | `PAGE` | `PG ← imm` | **Extensão do simulador.** O imediato vira o byte alto dos alvos de `JMP`/`BRC`: `PC ← (PG << 8) \| alvo`. Não mexe nos flags e `IgnoreJMPs` não a afeta. O montador a insere sozinho antes de cada `JMP`/`BRC` quando o programa passa de 256 palavras |
| `11000` | `BANK` | `RB ← imm` | **Extensão do simulador.** O imediato escolhe o banco de 256 bytes da RAM para `STR`, `LOD`, `STRX` e `LODX`; sem efeito com 128 bytes |

**Regras da ISA:**
- Operações de 8 bits usam módulo 256 (`& 0xFF`). Nunca usar `~x` em C# sem máscara: usar `(byte)(255 - x)` ou `(byte)(~x & 0xFF)`.
- **Somente** as 10 instruções ALU (`ADD..XNOR`, incl. `ADI/SUI`) alteram flags; todas as demais preservam os flags guardados.
- `IN`/`OUT`: o número da porta vem **diretamente do campo seletor `[7:5]` da instrução**, nunca do conteúdo de `R[porta]`. Portas inválidas (`0` ou `>5` em `IN`, `0` ou `>6` em `OUT`): leitura retorna `0`, escrita ignorada, aviso no trace.
- Opcodes não definidos (ou `STRX`/`LODX` fora da variante `Network`): agem como `NOP` e registram aviso no `StepTrace`.

## 3. Flags, ALU e `BRC`
Seja `q` (`int`, 9 bits, `0..511`) o resultado bruto da ALU e `r = (byte)(q & 0xFF)`:
- `ADD` / `ADI`: `q = a + b` (`OF = 1` quando `a + b ≥ 256`, carry real).
- `SUB` / `SUI`: `q = 0x100 | ((a − b) & 0xFF)` — **9º bit sempre ligado** (autor, 12/12/2026).
- `AND`, `OR`, `XOR`: `q = r` (`OF = 0`).
- `NAND`, `NOR`, `XNOR`: `q = 0x100 | r` — 9º bit sempre ligado (o inversor também inverte o 9º bit).
- **Definições do projeto (diferentes das convencionais):**
  - `OF = (q >> 8) & 1` (9º bit; **não** é overflow com sinal: `127 + 1` → `OF = 0`).
  - `PF = (r >> 7) & 1` (bit 7 = `1` para `128..255`; **não** é positividade com sinal).
  - `ZF = (r == 0)`. Complementos: `!OF`, `!ZF`.
  - `NF = PF AND NOT OF` (MSB e não carry out). Depois de SUB/SUI/NAND/NOR/XNOR, `NF = 0` e `OF = 1`.
- **Seletores `BRC` (campo `[7:5]`):** `1=PF`, `2=NF`, `3=ZF`, `4=!ZF`, `5=!OF`, `6=OF`. Valores `0` e `7` são reservados e nunca desviam. No assembly o flag é número `1..6` ou nome (`PF`, `NF`, `ZF`, `NZF`/`!ZF`, `NOF`/`!OF`, `OF`).

## 4. Modos `CFG` (bits `0..7`, iniciam em `0`)
O `CFG` é um **imediato de 8 bits** (`[15:8]` da palavra): `CFG 0x41` liga `ZeroReg` e `SafeMode` e desliga os outros seis; `CFG 0` desliga todos; `CFG 255` liga todos. Não existe "ligar só um": para manter um modo ligado, repita-o no próximo `CFG`.

| Bit | Modo | Efeito quando ligado (`1`) |
|---|---|---|
| `0` | `ZeroReg` | `R0` fica bloqueado em hardware: lê `0`, escrita ignorada, não captura resultados; o byte guardado permanece. Desligado, `R0` **captura todo resultado escrito no banco de registradores** (ALU, `ADI`/`SUI`, `LDI`, `LOD`, `LODX`, `IN`, `MOV`). |
| `1` | `FlagsLock` | Instruções ALU não atualizam os flags armazenados (o 9º bit combinacional `q` ainda é calculado). |
| `2` | `Debug` | Pausa o clock automático; CPU avança apenas por `Step`. |
| `3` | `RomMode` | Escritas na RAM (`STR`, `STRX`) são ignoradas; leituras normais. |
| `4` | `IgnoreJMPs` | `JMP` e `BRC` não desviam (`PC` segue para `(PC + 1) & 0xFF`). |
| `5` | `RCWCRAM` | Leituras da RAM devolvem `0` (sem apagar a célula); escritas gravam `0` na célula endereçada. |
| `6` | `SafeMode` | Em `ADD`/`ADI`, se há carry real (`q_8 == 1`), o byte gravado é `255`. Nas demais o 9º bit é sempre 1 e não indica estouro: o byte não satura. |
| `7` | `Bit7` | O bit é guardado (e editável no modo bancada), mas ainda não tem função definida pelo autor. |

**Interações e opções (`SimulatorOptions`):**
- `RomMode + RCWCRAM`: `RomMode` bloqueia escrita e leitura retorna `0` (`RomModeOverridesRcwCramWrite = true`).
- `SafeMode`: flags observam `q`/`r` **brutos antes da saturação** (`SafeModeFlagsUseRawResult = true`).
- Bits não usados por uma instrução são ignorados na execução e gravados como `0` ("cada instrução lê a parte desejada").

## 5. Codificação de 16 bits (`Isa.cs`) e Assembler
Layout do autor (bit 0 = LSB): **opcode `[4:0]`; A / porta / flag / modo `[7:5]`; B `[10:8]`; registrador de escrita D `[13:11]`; imediato, alvo do PC ou endereço da RAM `[15:8]`** (RAM tem 128 endereços = 7 bits, `[14:8]`). Os campos se sobrepõem e o opcode decide quais são lidos. `Isa.FieldSpans(formato)` descreve os campos de cada formato (a UI só colore e monta a legenda a partir dele).

| Formato | Campos usados | Sintaxe Assembly (ordem dos campos) |
|---|---|---|
| ALU 3-reg | `op A[7:5] B[10:8] D[13:11]` | `ADD Ra, Rb, Rd` |
| `ADI`/`SUI`/`LDI` | `op A[7:5] imm8[15:8]` (grava em A) | `ADI Ra, imm` / `LDI Ra, imm` |
| `STR`/`LOD` | `op A[7:5] addr7[14:8]` (`LOD` grava em A) | `STR Ra, [m]` / `LOD Ra, [m]` |
| `IN` | `op porta[7:5] D[13:11]` | `IN porta, Rd` |
| `OUT` | `op porta[7:5] B[10:8]` | `OUT porta, Rb` |
| `MOV` | `op A[7:5] D[13:11]` | `MOV Ra, Rd` |
| `JMP` | `op alvo[15:8]` | `JMP alvo` |
| `BRC` | `op flag[7:5] alvo[15:8]` | `BRC flag, alvo` |
| `CFG` | `op imm8[15:8]` | `CFG imediato` (número, `.define`, ou nomes de modos ligados por `\|`: `CFG ZeroReg\|SafeMode`) |
| `STRX`/`LODX` | `op A[7:5] B[10:8]` (`LODX` grava em A) | `STRX Rs, [Rj]` / `LODX Rd, [Rj]` |
| `NOP` / `HLT` | `op` | `NOP` / `HLT` |

- Só `ALU 3-reg`, `IN` e `MOV` gravam em `D`; `ADI`/`SUI`/`LDI`/`LOD`/`LODX` gravam no registrador do campo A.
- Operandos separados por vírgula **ou** espaço (`OUT 1 7`, `BRC 3 127`); registrador `R7` (ou só `7` em `IN`/`OUT`); a porta vem sempre primeiro. Arquivos `.hex` gravados antes desta versão (layout antigo) não valem: o formato não tem cabeçalho de versão.
- **Assembler / Desmontador / `.hex` (em `Wwpu.Core`, M2):** case-insensitive; `;` comentário; `rotulo:`; números decimal, `0x..`, `0b..`; `.define NOME valor`; apontar erros com número da linha; resolver rótulos; avisar se exceder 256 palavras; exportar/carregar lista `.hex` e mapear endereço ↔ linha do código-fonte.
- **Network indireto (`SimulatorOptions.IndirectMode`):** `Port6` (padrão: endereço = último valor escrito em `OUT 6`) ou `Register` (`R[B]`). Endereços `128..255`: mascarar com `& 0x7F` (`MaskIndirectRamAddress = true`).

## 6. Contrato `Wwpu.Core` (`Step()` e `StepTrace`)
- `Wwpu.Core` é C# puro (`net8.0`, `Nullable=enable`, determinístico, **zero** dependência do Godot).
- `Step()` executa 1 instrução (se `!Halted`) e retorna um `StepTrace` imutável contendo: `Cycle`, `InstructionCount`, `PcBefore`, `PcAfter`, `InstructionWord`, `DecodedInstruction` (opcode, mnemônico, campos A/B/D/imm/addr/porta/cond/modo/estado), `AluInputA`, `AluInputB`, `AluRawResult9Bit` (`q`), `AluByteResult` (`r`), `WrittenByte`, `WriteDestination`, `FlagsBefore`, `FlagsAfter`, `CfgBefore`, `CfgAfter`, `RamAccess` (leitura/escrita, endereço, valor), `PortAccess` (direção, porta, valor), `GpuEvent` (se houver), `HaltedAfter`, `Warnings`.
- A UI, o log e o datapath consomem **exclusivamente** `StepTrace` e snapshots de estado; nenhuma lógica da CPU vive na UI.

## 7. GPU 4BAGP (Variante `Gpu`)
- **Portas:** `OUT 2 = x1`, `OUT 3 = x0`, `OUT 4 = y1`, `OUT 5 = y0` (bits `0..3`, `& 0xF`), `OUT 6 = comando` (4 bits; dispara na escrita). `IN 1 = retorno`.
- **Grade:** `16 × 16` pixels (`0..15`), com `Buffer de Vídeo` e `Tela` separados.
- **Comandos (`godot/gpu_commands.json`, códigos provisórios `1..14` na ordem do relatório):** `1=DRW`, `2=CHR`, `3=NMB`, `4=MBS`, `5=MBC`, `6=CSC`, `7=CSB`, `8=CCH`, `9=CCB`, `10=CNB`, `11=PXD`, `12=NMD`, `13=CEV`, `14=PND`.
- **Operandos (autor, 14/12/2026, A16):** as 14 instruções usam três operandos generalizados e **é a própria instrução que define o alvo**: **Clear** (prefixo `C`: `CSC` tela, `CSB` buffer de vídeo, `CCH` display de caracteres, `CCB` buffer de caracteres, `CNB` display de número, `CEV` tudo), **Move Buffer** (prefixo `M`, buffer → display: `MBS` vídeo → tela, `MBC` caracteres → display de caracteres) e **Display**. Instrução sem prefixo `C` nem `M` escreve no **buffer** (`DRW`, `PND` no de vídeo; `CHR` no de caracteres; o `C` de `CHR` é de *Character*). **O display de número é o único sem buffer:** `NMB` escreve direto nele, `CNB` o limpa e `NMD` o lê. `PXD` e `NMD` só leem. `DRW` é o Bresenham abaixo (confirmado). `MBS`/`MBC` puxam o buffer para o display e o buffer continua (por isso existem `CSB`/`CCB`).
- **Semântica:** `PND` liga `(x0,y0)` no buffer; `DRW` rasteriza linha de Bresenham de `(x0,y0)` a `(x1,y1)` no buffer (`dx=|x1-x0|`, `dy=-|y1-y0|`, `sx=x0<x1?1:-1`, `sy=y0<y1?1:-1`, `e=dx+dy`; emite `(x,y)`, se fim para, senão `e2=2*e`: se `e2>=dy` faz `e+=dy; x+=sx`, se `e2<=dx` faz `e+=dx; y+=sy`; `N_pixels ≤ 16`); `MBS` copia buffer → tela; `CSC` limpa tela; `CSB` limpa buffer; `CEV` limpa tela, buffers e displays (caracteres e número); `PXD` retorna pixel `(x0,y0)` do buffer em `IN 1`. `MBC`, `CCH`, `CCB` e `CNB` estão completos; só **`CHR`, `NMB` e `NMD`** seguem com o **formato do operando provisório**, com aviso no trace, até o autor definir os campos: `CHR` guarda o caractere ASCII `(x1 << 4) | x0` (fora de 32..126 aparece `?`; o buffer tem 16 posições e o mais antigo sai), `NMB` mostra o número `(x1 << 4) | x0` e `NMD` o devolve em `IN 1`. O compilador de C e Python usa esse formato em `print` (A17).

## 7b. Rede (Variante `Network`)
Documento oficial do autor: `OUT 1` = controle, `OUT 2` = dado de rede, `OUT 3` = IP, `OUT 6` = índice de `STRX`/`LODX`; `IN 1` = usuário, `IN 2` = rede. Escrever `255` em `OUT 1` **limpa `IN 1` e `IN 2`** (hipótese: "as entradas" = as duas de rede). Mensagem de até 16 bytes terminada por Enter (`250`). O hardware não definiu entrega de pacotes; o simulador só mostra as portas no painel Rede.

## 8. Interface Godot (Seção 3 do Prompt Mestre)
- **Layout:** barra de controle no topo; tela de lâmpadas à esquerda; painéis de estado ao centro; editor `CodeEdit` à direita (realce de sintaxe, nº linhas, erros do assembler, linha do `PC` destacada); trace embaixo (começa recolhido, para a tela de lâmpadas ter altura). Tema escuro próprio ("sala de máquinas de redstone": acento vermelho-redstone nos controles, âmbar só nas lâmpadas), fonte monoespaçada nos dados e sem-serifa nos rótulos, textos em português.
- **Lâmpadas:** TELA `16×16` principal + BUFFER DE VÍDEO recolhível ao lado + displays de caracteres e de número (7 segmentos) abaixo. Escala `1×1` (`16×16`) ou `2×2` (`32×32`) trocável ao vivo; zoom inteiro `8..32` (passo 8), salvo em `user://settings.cfg`. Texturas 16×16 pixel art originais (`textures/lamp_off.png` marrom-acinzentado escuro sombreado e `lamp_on.png` amarelo-alaranjado quente com miolo claro e halo suave; `TextureFilter.Nearest`; override por PNGs do usuário). Controle único em `_Draw()` sob demanda, opções de linhas entre lâmpadas e bloom.
- **Painéis (centro):** seletor global de base (`Dec/Hex/Bin/Sinal`), destaque `verde = escrito` / `azul = lido`: `Flags` (`OF,!OF,ZF,!ZF,PF,NF`, última ALU, aviso `FlagsLock`); `Registradores` (`R0..R7`, marcas `Ra/Rb/Rd`, estado `R0`); `CPU` (`PC`, palavra 16b colorida, mnemônico, halt, ciclos/instruções, Hz); `CFG` (8 bits, modo bancada opcional); `RAM` (`16×8` hex+ASCII, bancos de 256 bytes, edição duplo clique, busca); `PM` (páginas de 256 endereços, hex+desmontagem, breakpoints, endereço ↔ linha); `Portas` (`IN 1..5` num+chaves, `OUT 1..6` + histórico); `GPU` / `Rede`; `Estado completo` (tabela unificada + copiar texto); `Trace` (circular 1000 linhas + CSV).
- **Datapath:** diagrama conceitual (marcado explicitamente como conceitual) com blocos da Figura 1 (`PC`, `Memória de Programa`, `Decodificador`, `Registradores`, `ALU`, `Status/CFG`, `RAM`, `Portas E/S`, `4BAGP`), destaque de blocos/setas usados e valores nos barramentos (`endereço`, `instrução`, `A`, `B`, `resultado`, `9º bit`).
- **Controles:** Run/Pause (`Espaço`), Step (`F10`), N ciclos, até HLT/breakpoint, Reset (`Ctrl+R`), slider log `0,14..2000 Hz` + `Tempo real (7 s)`, Montar+Carregar (`F5`; `Ctrl+S` salva e monta, abrindo "Salvar" se ainda não há arquivo), breakpoints também na margem do editor, drag-and-drop `.asm`/`.hex`, abrir/salvar, variante, escala, opcional teclado (`WASD, T, Y, J, K`) → `IN 2`. `F9` liga/desliga o breakpoint na linha do cursor (alternativa por teclado ao clique na margem). `F11` (ou a caixa "Tela cheia") alterna janela e tela cheia, e a escolha é salva.
- **Linguagens (`Linguagem` no editor):** Assembly (padrão), C e Python. Com C ou Python, `F5` compila (`Wwpu.Compiler`), monta e carrega; a linha do PC, os breakpoints e a lista de erros usam as linhas do código-fonte; "Ver assembly gerado" abre uma janela com o assembly (copiar / usar como assembly). Abrir um `.c` ou `.py` escolhe a linguagem; o botão `F5` passa a dizer "Compilar + Carregar". Detalhes em `docs/COMPILADOR.md`.
- **Referência (`F1`):** janela "Instruções da WWPU Mini" (não modal; `F1` ou `Esc` fecham) com três abas: **Instruções** (as 23 instruções em ordem de opcode, com busca, sintaxe, resumo, campos coloridos e exemplo) **Como escrever** (regras do assembly, flags, modos `CFG` e um programa completo) e **C e Python** (o que o compilador aceita, limites e um exemplo nas duas linguagens, vindos de `LanguageGuide`). O conteúdo vem de `Wwpu.Core.InstructionCatalog`, testado em `InstructionCatalogTests` (cobre o mnemônico de cada opcode e roda o exemplo completo).
- **Acessibilidade:** texto ≥ 4,5:1 e bordas de controles/campos editáveis/trilho do slider ≥ 3:1 (conferido por `scripts/check_ui_contrast.gd`); foco de teclado visível (acento, 2 px); controles sem rótulo (`Executar N`, clock, variante, bases, escala) têm nome acessível e dica; nada depende só de cor (estado em texto, dígitos 0/1, diagnósticos em texto); escala da UI por `Ctrl +/−/0`.

## 9. Testes Obrigatórios (Anexo A7 — `SafeMode` e `FlagsLock` off, salvo indicação)
1. `127 + 1` → `R=128, OF=0, PF=1, ZF=0` | 2. `255 + 1` → `R=0, OF=1, PF=0, ZF=1` | 3. `250 + 10` → `R=4, OF=1, PF=0`
4. `200 + 0` → `R=200, OF=0, PF=1` | 5. `250 + 10` (`SafeMode=1`) → `R=255` | 6. `FlagsLock`: conta prévia, travar, nova conta → flags guardados intactos
7. `RomMode`: `STR` e `LOD` mesmo endereço → conteúdo anterior preservado | 8. `RCWCRAM`: ler não-nula → `0`; gravar não-nulo → grava `0`
9. `ZeroReg`: `LDI R0,9`, ligar, ler `R0` (`0`), desligar, ler `R0` (`9`) | 10. `IgnoreJMPs` ao redor de `JMP`/`BRC` → sem desvio
11. `IN`/`OUT` mesmo seletor → só banco da direção usada | 12. Porta pelo campo seletor → alterar `R[porta]` não muda porta
13. `NAND`/`NOR`/`XNOR` → 8 bits (`NAND 0xFF,0xFF = 0x00`) | 14. `LDI R1,10` + `ADI R1,1` → `R1=11`
15. Programa `LDI R1,127` / `LDI R2,1` / `ADD R1,R2,R3` / `HLT` → `R3=128, OF=0, PF=1, ZF=0`
