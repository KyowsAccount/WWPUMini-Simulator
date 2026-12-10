# SPEC — WWPU Mini Simulator (Resumo Normativo)

> Fonte: `WWPU_Mini_Technical_Report.md` (v1.0, 16/11/2026, ZeroFlagged / ORE) + Anexo A + Prompt Mestre. Consulte o relatório apenas se surgir dúvida pontual; todas as hipóteses para pontos em aberto (Apêndice B) estão em `docs/DECISOES.md`.

## 1. Arquitetura e Variantes
- **Baseline:** CPU de 8 bits (`byte`, bits `0..7`), organização Harvard (sem pipeline), 8 registradores gerais `R0..R7` de 8 bits com leitura dupla simulada (Ra e Rb).
- **Memórias:** Memória de programa (PM) `256 × 16 bits` (512 B) e RAM de dados `128 × 8 bits` (128 B), espaços separados.
- **PC e Instrução:** PC de 8 bits (wrap mod 256: `255 → 0`); palavra de 16 bits com opcode de 5 bits `[15:11]`.
- **Tempo:** Clock nominal `T_clk ≈ 7 s` (`f_clk ≈ 0,142857 Hz`). Hipótese do simulador: cada instrução ocupa 1 palavra e leva 1 ciclo (`CPI = 1`).
- **E/S mapeada em portas:** 5 entradas (`IN 1..5`, 8 bits) e 6 saídas (`OUT 1..6`, 8 bits), bancos independentes por direção.
- **Variantes (`CpuVariant`):**
  - `Normal`: 20 instruções principais + `NOP`, portas de uso geral.
  - `Gpu`: 20 instruções principais + `NOP` + subsistema 4BAGP mapeado em `OUT 2..6` e `IN 1`.
  - `Network`: 22 instruções principais (`STRX`, `LODX`) + `NOP`. Rede externa fica fora do `Wwpu.Core` (M6).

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
| `01011` | `STR` | `RAM[m] ← Ra` | Escrita direta na RAM (`m ∈ 0..127`) |
| `01100` | `LOD` | `Ra ← RAM[m]` | Leitura direta da RAM (`m ∈ 0..127`) |
| `01101` | `IN` | `Rd ← entrada[porta]` | Campo `A` = porta (`1..5`); `D` = destino |
| `01110` | `OUT` | `saída[porta] ← Rb` | Campo `A` = porta (`1..6`); `Rb` = dado |
| `01111` | `JMP` | `PC ← alvo` | Salto incondicional |
| `10000` | `BRC` | `se cond, PC ← alvo` | Salto condicional pelos flags guardados |
| `10001` | `LDI` | `Ra ← imm` | Carga imediata de 8 bits |
| `10010` | `MOV` | `Rd ← Ra` | Cópia entre registradores |
| `10011` | `HLT` | Para execução | Estado `Halted = true`; preserva flags |
| `10100` | `CFG` | `CFG[modo] ← estado` | Liga/desliga modo `0..6` (bit 7 reservado) |
| `10101` | `STRX` | `RAM[end] ← Ra` | Só variante `Network`; endereço indireto |
| `10110` | `LODX` | `Rd ← RAM[end]` | Só variante `Network`; endereço indireto |

**Regras da ISA:**
- Operações de 8 bits usam módulo 256 (`& 0xFF`). Nunca usar `~x` em C# sem máscara: usar `(byte)(255 - x)` ou `(byte)(~x & 0xFF)`.
- **Somente** as 10 instruções ALU (`ADD..XNOR`, incl. `ADI/SUI`) alteram flags; todas as demais preservam os flags guardados.
- `IN`/`OUT`: o número da porta vem **diretamente do campo seletor `[10:8]` da instrução**, nunca do conteúdo de `R[porta]`. Portas inválidas (`0` ou `>5` em `IN`, `0` ou `>6` em `OUT`): leitura retorna `0`, escrita ignorada, aviso no trace.
- Opcodes não definidos (ou `STRX`/`LODX` fora da variante `Network`): agem como `NOP` e registram aviso no `StepTrace`.

## 3. Flags, ALU e `BRC`
Seja `q` (`int`, 9 bits, `0..511`) o resultado bruto da ALU e `r = (byte)(q & 0xFF)`:
- `ADD` / `ADI`: `q = a + b` (`OF = 1` quando `a + b ≥ 256`).
- `SUB` / `SUI`: `q = (a - b) & 0x1FF` (bit 8 = borrow quando `a < b`).
- Lógicas (`AND`, `OR`, `XOR`, `NAND`, `NOR`, `XNOR`): `q = r` (`OF = 0`).
- **Definições do projeto (diferentes das convencionais):**
  - `OF = (q >> 8) & 1` (9º bit; **não** é overflow com sinal: `127 + 1` → `OF = 0`).
  - `PF = (r >> 7) & 1` (bit 7 = `1` para `128..255`; **não** é positividade com sinal).
  - `ZF = (r == 0)`. Complementos: `!OF = !OF`, `!ZF = !ZF`.
  - `NF = !PF` (hipótese isolada em `Alu.ComputeNf()` com comentário `TODO`).
- **Seletores `BRC` (`[10:8]`):** `1=OF (OF)`, `2=!OF (NOF)`, `3=ZF (ZF)`, `4=!ZF (NZF)`, `5=PF (PF)`, `6=NF (NF)`. Valores `0` e `7` são reservados e nunca desviam.

## 4. Modos `CFG` (bits `0..7`, iniciam em `0`)
| Bit | Modo | Efeito quando ligado (`1`) |
|---|---|---|
| `0` | `ZeroReg` | Ler `R0` devolve `0`; escrita em `R0` é ignorada. Byte guardado em `R0` permanece intacto. |
| `1` | `FlagsLock` | Instruções ALU não atualizam os flags armazenados (o 9º bit combinacional `q` ainda é calculado). |
| `2` | `Debug` | Pausa o clock automático; CPU avança apenas por `Step`. |
| `3` | `RomMode` | Escritas na RAM (`STR`, `STRX`) são ignoradas; leituras normais. |
| `4` | `IgnoreJMPs` | `JMP` e `BRC` não desviam (`PC` segue para `(PC + 1) & 0xFF`). |
| `5` | `RCWCRAM` | Leituras da RAM devolvem `0` (sem apagar a célula); escritas gravam `0` na célula endereçada. |
| `6` | `SafeMode` | Se `q_8 == 1` (`OF` bruto = 1), o byte gravado no destino é `255` (incl. `SUB`/`SUI`). |
| `7` | `Reserved` | Sem efeito atribuído. |

**Interações e opções (`SimulatorOptions`):**
- `RomMode + RCWCRAM`: `RomMode` bloqueia escrita e leitura retorna `0` (`RomModeOverridesRcwCramWrite = true`).
- `SafeMode`: flags observam `q`/`r` **brutos antes da saturação** (`SafeModeFlagsUseRawResult = true`).
- `R0LatchesResult` (padrão `false`): quando `true` e `ZeroReg = 0`, todo resultado escrito em registrador também é copiado para `R0`.

## 5. Codificação de 16 bits (`Isa.cs`) e Assembler
| Formato | Layout `[15:0]` | Sintaxe Assembly |
|---|---|---|
| ALU 3-reg | `[15:11]=op [10:8]=A [7:5]=B [4:2]=D [1:0]=0` | `ADD Ra, Rb, Rd` |
| `ADI`/`SUI`/`LDI` | `[15:11]=op [10:8]=A [7:0]=imm8` | `ADI Ra, imm` / `LDI Ra, imm` |
| `STR`/`LOD` | `[15:11]=op [10:8]=A [6:0]=addr7` (`[7]=0`) | `STR Ra, [m]` / `LOD Ra, [m]` |
| `IN` / `OUT` | `IN`: `[15:11]=op [10:8]=porta [4:2]=D` / `OUT`: `[15:11]=op [10:8]=porta [7:5]=B` | `IN Rd, porta` / `OUT Rb, porta` |
| `MOV` | `[15:11]=op [10:8]=A [4:2]=D` | `MOV Ra, Rd` |
| `JMP` / `BRC` | `JMP`: `[15:11]=op [7:0]=alvo8` / `BRC`: `[15:11]=op [10:8]=cond3 [7:0]=alvo8` | `JMP alvo` / `BRC ZF, alvo` |
| `CFG` | `[15:11]=op [10:8]=modo3 [0]=estado1` | `CFG SafeMode, 1` |
| `NOP` / `HLT` | `[15:11]=op [10:0]=0` | `NOP` / `HLT` |
| `STRX`/`LODX` | `[15:11]=op [10:8]=A [7:5]=B` (`STRX`: `A=Rs,B=Rj`; `LODX`: `A=Rd,B=Rj`) | `STRX Rs, [Rj]` / `LODX Rd, [Rj]` |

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
- **Semântica inicial:** `PND` liga `(x0,y0)` no buffer; `DRW` rasteriza linha de Bresenham de `(x0,y0)` a `(x1,y1)` no buffer (`dx=|x1-x0|`, `dy=-|y1-y0|`, `sx=x0<x1?1:-1`, `sy=y0<y1?1:-1`, `e=dx+dy`; emite `(x,y)`, se fim para, senão `e2=2*e`: se `e2>=dy` faz `e+=dy; x+=sx`, se `e2<=dx` faz `e+=dx; y+=sy`; `N_pixels ≤ 16`); `MBS` copia buffer → tela; `CSC` limpa tela; `CSB` limpa buffer; `CEV` limpa tela, buffer e stubs; `PXD` retorna pixel `(x0,y0)` do buffer em `IN 1`. `CHR, NMB, MBC, CCH, CCB, CNB, NMD` iniciam como stubs documentados.

## 8. Interface Godot (Seção 3 do Prompt Mestre)
- **Layout:** barra de controle no topo; tela de lâmpadas à esquerda; painéis de estado ao centro; editor `CodeEdit` à direita (realce de sintaxe, nº linhas, erros do assembler, linha do `PC` destacada); trace recolhível embaixo. Tema escuro, fonte monoespaçada, textos em português.
- **Lâmpadas:** TELA `16×16` principal + BUFFER DE VÍDEO recolhível ao lado + stubs de display de caracteres e 7 segmentos abaixo. Escala `1×1` (`16×16`) ou `2×2` (`32×32`) trocável ao vivo; zoom inteiro `8..32` (passo 8), salvo em `user://settings.cfg`. Texturas 16×16 pixel art originais (`textures/lamp_off.png` marrom-acinzentado escuro sombreado e `lamp_on.png` amarelo-alaranjado quente com miolo claro e halo suave; `TextureFilter.Nearest`; override por PNGs do usuário). Controle único em `_Draw()` sob demanda, opções de linhas entre lâmpadas e bloom.
- **Painéis (centro):** seletor global de base (`Dec/Hex/Bin/Sinal`), destaque `verde = escrito` / `azul = lido`: `Flags` (`OF,!OF,ZF,!ZF,PF,NF`, última ALU, aviso `FlagsLock`); `Registradores` (`R0..R7`, marcas `Ra/Rb/Rd`, estado `R0`); `CPU` (`PC`, palavra 16b colorida, mnemônico, halt, ciclos/instruções, Hz); `CFG` (8 bits, modo bancada opcional); `RAM` (`16×8` hex+ASCII, edição duplo clique, busca); `PM` (256 endereços, hex+desmontagem, breakpoints, endereço ↔ linha); `Portas` (`IN 1..5` num+chaves, `OUT 1..6` + histórico); `GPU` / `Rede`; `Estado completo` (tabela unificada + copiar texto); `Trace` (circular 1000 linhas + CSV).
- **Datapath:** diagrama conceitual (marcado explicitamente como conceitual) com blocos da Figura 1 (`PC`, `Memória de Programa`, `Decodificador`, `Registradores`, `ALU`, `Status/CFG`, `RAM`, `Portas E/S`, `4BAGP`), destaque de blocos/setas usados e valores nos barramentos (`endereço`, `instrução`, `A`, `B`, `resultado`, `9º bit`).
- **Controles:** Run/Pause (`Espaço`), Step (`F10`), N ciclos, até HLT/breakpoint, Reset (`Ctrl+R`), slider log `0,14..2000 Hz` + `Tempo real (7 s)`, Montar+Carregar (`Ctrl+S`/`F5`), drag-and-drop `.asm`/`.hex`, abrir/salvar, variante, escala, opcional teclado (`WASD, T, Y, J, K`) → `IN 2`.

## 9. Testes Obrigatórios (Anexo A7 — `SafeMode` e `FlagsLock` off, salvo indicação)
1. `127 + 1` → `R=128, OF=0, PF=1, ZF=0` | 2. `255 + 1` → `R=0, OF=1, PF=0, ZF=1` | 3. `250 + 10` → `R=4, OF=1, PF=0`
4. `200 + 0` → `R=200, OF=0, PF=1` | 5. `250 + 10` (`SafeMode=1`) → `R=255` | 6. `FlagsLock`: conta prévia, travar, nova conta → flags guardados intactos
7. `RomMode`: `STR` e `LOD` mesmo endereço → conteúdo anterior preservado | 8. `RCWCRAM`: ler não-nula → `0`; gravar não-nulo → grava `0`
9. `ZeroReg`: `LDI R0,9`, ligar, ler `R0` (`0`), desligar, ler `R0` (`9`) | 10. `IgnoreJMPs` ao redor de `JMP`/`BRC` → sem desvio
11. `IN`/`OUT` mesmo seletor → só banco da direção usada | 12. Porta pelo campo seletor → alterar `R[porta]` não muda porta
13. `NAND`/`NOR`/`XNOR` → 8 bits (`NAND 0xFF,0xFF = 0x00`) | 14. `LDI R1,10` + `ADI R1,1` → `R1=11`
15. Programa `LDI R1,127` / `LDI R2,1` / `ADD R1,R2,R3` / `HLT` → `R3=128, OF=0, PF=1, ZF=0`
