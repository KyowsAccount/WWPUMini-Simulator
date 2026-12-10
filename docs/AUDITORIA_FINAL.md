# Auditoria Final (M8) — WWPU Mini Simulator

- **Commit auditado:** `b2d1fa8` (`main`, marcos `M0` a `M7`, incluindo `M6` opcional)
- **Escopo:** revisão **somente leitura** de `src/Wwpu.Core/`, `tests/Wwpu.Tests/`, `godot/`, `examples/`, `scripts/`, `docs/` e `README.md` contra `docs/PROMPT_MESTRE.md` (Seções 2, 3, 5, 6 e Anexo A / Tabela A7), `docs/SPEC.md`, `docs/DECISOES.md` e `docs/AUDITORIA_M2.md`. Nenhum arquivo de código, cena, textura ou exemplo foi alterado nesta etapa.
- **Veredito:** **APROVADO — PRONTO PARA ENTREGA** (**0 divergências críticas**, **0 divergências médias**, **3 observações baixas** `O1`–`O3`, **1 nota informativa** `O4` e **1 limite de ambiente** `O5`).

## Evidências de Build, Testes e Invariantes
- **Compilação (`dotnet build WwpuMiniSimulator.sln --nologo -v q`):** `0` erros, `0` avisos (`Wwpu.Core`, `Wwpu.Tests` e `Wwpu.Godot` em `Godot.NET.Sdk/4.7.2`, `net8.0`, `Nullable=enable`).
- **Testes automatizados (`dotnet test WwpuMiniSimulator.sln --no-build --nologo -v q`):** **202/202 passando** (`0` falhas, `0` pulados).
- **Pureza do núcleo (`grep -rn "Godot" src/Wwpu.Core/`):** **0** dependências do Godot (apenas comentários XML em `Gpu4Bagp.cs:130` e `WwpuCpu.cs:8`).
- **Desacoplamento da rede (`grep -rn "VirtualNetworkSwitch" src/Wwpu.Core/WwpuCpu.cs`):** **0** referências em `WwpuCpu.cs`.
- **Isolamento do `NF` (`grep -rn "TODO" src/Wwpu.Core/`):** `Alu.ComputeNf()` isolado em `src/Wwpu.Core/Alu.cs:41` conforme Apêndice B4.
- **Índices de porta 1-based (`grep -rn "Inputs\[0\]\|Outputs\[0\]" godot/Scripts/`):** **0** ocorrências (`IN 1..5` e `OUT 1..6` respeitados).
- **Texturas das lâmpadas (`godot/textures/lamp_off.png`, `lamp_on.png`):** PNGs originais `16 x 16, 8-bit/color RGBA` gerados por `scripts/generate_lamp_textures.py`.
- **Limites normativos (`AGENTS.md` §5):** `AGENTS.md` = 37 linhas (≤ 60), `docs/SPEC.md` = 119 linhas (≤ 250), `docs/HANDOFF.md` ≤ 40 linhas.

---

## 1. Critério de Pronto (Seção 6 do Prompt Mestre)

| Requisito (Seção 6) | Status | Evidência verificada |
|---|---|---|
| Todos os testes do Anexo A7 passam | **Conforme** | `tests/Wwpu.Tests/CpuA7Tests.cs:10-169` — 15/15 cenários passando dentro da suíte `202/202`. |
| Cada item da Seção 3 existe e funciona (incl. `1×1` e `2×2` e `Estado completo`) | **Conforme** | `godot/Scripts/LampMatrixControl.cs`, `LampPanel.cs`, `Main.cs`, `CpuRegsInspectorTab.cs`, `RamInspectorTab.cs`, `ProgramMemoryTab.cs`, `PortsPeripheralsTab.cs`, `FullStateTab.cs`, `DatapathPanel.cs`, `TraceBottomPanel.cs`, `AssemblyEditorPanel.cs`. |
| `README.md` explica como abrir, montar, rodar e testar | **Conforme** | `README.md:1-62` cobre requisitos (.NET 8 + Godot 4.7.2), estrutura, `dotnet build`/`test`, Godot `F5`/`Ctrl+S`, atalhos, exemplos, customização e exportação desktop (`scripts/export_desktop.sh` + `godot/export_presets.cfg.example`). |
| `docs/DECISOES.md` lista todas as hipóteses | **Conforme** | `docs/DECISOES.md:1-65` documenta `B1`–`B10` e `§1–25`, isolados em `SimulatorOptions.cs`, `Isa.cs`, `Alu.cs`, `godot/gpu_commands.json` e `VirtualNetworkSwitch.cs`. |
| `examples/` tem contador, soma com overflow, loop com BRC, uso de CFG e teste de portas | **Conforme** | `01_contador.asm`, `02_soma_com_overflow.asm`, `03_loop_com_brc.asm`, `04_uso_de_cfg.asm`, `05_teste_de_portas.asm` (+ `06_gpu_4bagp_demo.asm`, `07_network_indireto.asm`, `08_network_switch_loopback.asm`), todos montados e executados em `tests/Wwpu.Tests/ExamplesTests.cs:11-121`. |
| `docs/AUDITORIA_FINAL.md` existe e não deixa divergências críticas abertas | **Conforme** | Este documento confirma `0` divergências críticas e `0` médias abertas. |

---

## 2. Arquitetura (Seção 2) e Especificação Técnica (Anexo A1–A6 / `SPEC.md`)

| Seção | Status | Evidência verificada |
|---|---|---|
| **Contrato `Step()` / `StepTrace` e separação UI/CPU** | **Conforme** | `WwpuCpu.Step()` (`WwpuCpu.cs:155-213`) retorna registro imutável `StepTrace` (`StepTrace.cs:63-107`). `SimulatorHost.cs` e scripts em `godot/Scripts/` consomem apenas APIs públicas, `StepTrace` e `CpuSnapshot`. |
| **A1 Máquina** | **Conforme** | CPU 8 bits, Harvard (PM `256×16` + RAM `128×8`), 8 GPRs `R0..R7`, PC 8 bits (`& 0xFF`), `IN 1..5` e `OUT 1..6` independentes, variantes `Normal`, `Gpu` e `Network`. |
| **A2 ISA** | **Conforme** | `Isa.cs` e `WwpuCpu.cs:215-386`: 20 instruções principais + `NOP` + `STRX`/`LODX` (`Network`); mod 256; `(byte)(255 - x)` em `NAND/NOR/XNOR`; flags atualizados só nas 10 ALU; porta vinda de `d.Port` (`[10:8]`); opcode indefinido age como NOP com aviso (`UndefinedOpcodeActsAsNop = true`). |
| **A3 Flags & `BRC`** | **Conforme** | `Alu.cs` e `CpuFlags.cs`: `OF = bit 8` (`q`), `PF = bit 7` (`r`), `ZF = (r == 0)`, `!OF`, `!ZF`, `NF = !PF` em `Alu.ComputeNf()` (`TODO`), `SUB/SUI` com borrow `(a - b) & 0x1FF`, lógicas com `OF = 0`, `BRC` seletores `1..6` (`0`/`7` reservados). |
| **A4 CFG** | **Conforme** | `CfgMode.cs` e `WwpuCpu.cs`: modos `0..6` e bit 7 `Reserved`; `ZeroReg` preserva byte interno de `R0`; `FlagsLock`; `RomMode + RCWCRAM`; `SafeMode` pré-saturação (incl. `SUB/SUI` e `FlagsLock`); `R0LatchesResult` padrão `false`. |
| **A5 Codificação & Assembler** | **Conforme** | Layout centralizado em `Isa.cs`. `Assembler.cs` (2 passos, case-insensitive, `;`, rótulos, `.define` dec/`0x`/`0b`, erros com linha, limite 256 palavras, mapa endereço↔linha), `Disassembler.cs` e `HexLoader.cs`. |
| **A6 Variantes (`Gpu` e `Network`)** | **Conforme** | `Gpu4Bagp.cs` + `godot/gpu_commands.json` (`"provisional": true`, códigos `1..14`, alias `PNT`→`PND`, `DRW` Bresenham, `MBS`, `CSC`, `CSB`, `CEV`, `PXD`→`IN 1`, stubs `CHR/NMB/MBC/CCH/CCB/CNB/NMD` com aviso). `Network`: `STRX`/`LODX` (`Port6`/`Register`, `& 0x7F`) e `VirtualNetworkSwitch.cs` externo ao núcleo. |

---

## 3. Matriz dos 15 Testes Obrigatórios (Tabela A7)

| # | Caso obrigatório (A7) | Teste em `tests/Wwpu.Tests/CpuA7Tests.cs` | Resultado |
|---|---|---|---|
| 1–4 | `127+1`, `255+1`, `250+10`, `200+0` (resultado e `OF/PF/ZF`) | `A7_Addition_ResultAndFlags` (`L10-22`) | **PASS** |
| 5 | `250 + 10` com `SafeMode = 1` → `R = 255` | `A7_SafeMode_Saturates250Plus10` (`L24-33`) | **PASS** |
| 6 | `FlagsLock`: conta prévia, travar, nova conta → flags intactos | `A7_FlagsLock_KeepsStoredFlags` (`L35-47`) | **PASS** |
| 7 | `RomMode`: `STR` e `LOD` no mesmo endereço preservam conteúdo | `A7_RomMode_PreservesRamContent` (`L49-58`) | **PASS** |
| 8 | `RCWCRAM`: leitura devolve `0` (sem apagar); escrita grava `0` | `A7_RcwCram_ReadsZeroAndWritesZero` (`L60-74`) | **PASS** |
| 9 | `ZeroReg`: `LDI R0,9`, ligar (`0`), desligar (`9`) | `A7_ZeroReg_ReadsZeroButKeepsStoredByte` (`L76-86`) | **PASS** |
| 10 | `IgnoreJMPs` ao redor de `JMP`/`BRC` → nenhum desvio | `A7_IgnoreJmps_NoBranchHappens` (`L88-105`) | **PASS** |
| 11 | `IN`/`OUT` com o mesmo seletor usam bancos independentes | `A7_InAndOut_WithSameSelectorUseDifferentBanks` (`L107-116`) | **PASS** |
| 12 | Porta pelo campo seletor (alterar `R[porta]` não muda porta `OUT`/`IN`) | `A7_PortComesFromSelectorField_NotRegisterContent` (`L118-137`) | **PASS** |
| 13 | `NAND`/`NOR`/`XNOR` em 8 bits (`NAND 0xFF,0xFF = 0x00`) | `A7_NandNorXnor_AreEightBit` (`L139-151`) | **PASS** |
| 14 | `LDI R1,10` seguido de `ADI R1,1` → `R1 = 11` | `A7_LdiThenAdi_GivesEleven` (`L153-158`) | **PASS** |
| 15 | Programa `LDI R1,127` / `LDI R2,1` / `ADD R1,R2,R3` / `HLT` | `A7_ReportExampleProgram` (`L160-169`) | **PASS** |

---

## 4. Interface Godot (Seção 3.1 a 3.6 do Prompt Mestre)

| Subseção | Status | Evidência verificada (`godot/Scripts/` e `godot/`) |
|---|---|---|
| **3.1 Janela** | **Conforme** | `Main.cs:176-261` e `UiThemeFactory.cs:25-78`: barra no topo, lâmpadas à esquerda, inspetor ao centro, editor à direita, trace recolhível embaixo; tema escuro, fonte monoespaçada e textos em PT-BR. |
| **3.2 Grade de lâmpadas** | **Conforme** | `LampPanel.cs:63-168`, `LampMatrixControl.cs:22-183`, `LampTextureProvider.cs:13-62`, `SimulatorSettings.cs:10-86`: TELA `16×16`, BUFFER DE VÍDEO recolhível, stubs caractere/7-seg, `1×1`/`2×2` ao vivo, zoom `8..32` (passo 8), `user://settings.cfg`, PNGs 16×16 com override sem recompilar, `TextureFilter.Nearest`, `_Draw()` sob demanda, grade e bloom. |
| **3.3 Painéis de estado** | **Conforme** | `Main.cs:388-458`, `NumberBase.cs`, `CpuRegsInspectorTab.cs`, `RamInspectorTab.cs`, `ProgramMemoryTab.cs`, `PortsPeripheralsTab.cs`, `FullStateTab.cs`, `TraceBottomPanel.cs`: base global (`Dec/Hex/Bin/Sinal`), destaque verde/azul, Flags + última ALU 9b + aviso `FlagsLock`, `R0..R7` (`Ra/Rb/Rd` + `R0`), CPU interna (palavra 16b colorida, ciclos/Hz), CFG 8 bits + modo bancada pausado, RAM `16×8` hex+ASCII + duplo clique + busca, PM 256 endereços + breakpoints + endereço↔linha, `IN 1–5` num+8 chaves, `OUT 1–6` + histórico, GPU, Rede só na variante Network, `Estado completo` + copiar texto, Trace circular 1000 linhas + CSV RFC 4180. |
| **3.4 Datapath** | **Conforme** | `DatapathPanel.cs:33-189`: diagrama com os 9 blocos da Figura 1, setas sólidas (dados/endereço) e tracejadas (controle/status), valores ao vivo via `StepTrace` e legenda explícita `DIAGRAMA CONCEITUAL (Figura 1 do relatório — não representa netlist física)`. |
| **3.5 Controles** | **Conforme** | `Main.cs:122-174,263-386,620-684`: `Espaço`, `F10`, `Executar N`, `Até HLT/BP`, `Ctrl+R`, slider log `0,14..2000 Hz` + `Tempo real (7 s)`, `Ctrl+S`/`F5`, drag-and-drop `.asm`/`.hex`, Abrir/Salvar, variante, escala e `Teclado → IN 2` (`WASD/TYJK`) com editor sem foco. |
| **3.6 Editor** | **Conforme** | `AssemblyEditorPanel.cs:70-209` e `AssemblySyntaxHighlighter.cs:8-158`: `CodeEdit` com realce de sintaxe, números de linha, erros/avisos clicáveis com destaque e marcação da linha do `PC`. |

---

## 5. Fechamento da Auditoria Anterior (`docs/AUDITORIA_M2.md`)

| Item M2R | Estado atual | Evidência de encerramento |
|---|---|---|
| **D1** (`WwpuCpu.cs:229`) | **Resolvido** | `ctx.NextPc = _pc` quando `UndefinedOpcodeActsAsNop == false`; regressão em `ExamplesTests.cs:126-132`. |
| **D2** (`StepTrace.cs:21`, `WwpuCpu.cs:430-441`) | **Resolvido no núcleo** | `RegisterWrite.R0Latched` adicionado ao `StepTrace`; regressão em `ExamplesTests.cs:134-138` (ver `O3`). |
| **D3** (`Assembler.cs:731-744`) | **Resolvido** | `long.TryParse` + checagem `hexVal > int.MaxValue`; regressão em `ExamplesTests.cs:140-143`. |
| **D4** (`docs/DECISOES.md:13`) | **Resolvido** | Referência corrigida para `WwpuCpu.cs, StepTrace.cs`. |
| **D5a** (`CpuA7Tests.cs:122-137`) | **Resolvido** | Caso espelho `IN(3, 4)` adicionado a `A7_PortComesFromSelectorField_NotRegisterContent`. |
| **D5b** (`PortsPeripheralsTab.cs:62,88`, `FullStateTab.cs:149,155`) | **Verificado conforme** | Iteração estritamente `1..5` e `1..6`; zero acessos ao índice `0`. |
| **D5c** (`WwpuCpu.cs:65`) | **Esperado (`B3`)** | `_flags = default` pós-Reset até a primeira instrução ALU. |

---

## 6. Observações Remanescentes e Limite de Ambiente

Nenhuma divergência crítica ou média encontrada. Itens abaixo são **não bloqueantes**:

- **O1 (Baixa — `godot/Scripts/Main.cs:544,552`):** `Executar N` e `Até HLT/BP` chamam `RunBatch(..., stopOnDebugMode: false)`. O clock automático (`_Process` e `Espaço`) respeita `CFG.Debug = 1` corretamente, mas ações manuais em lote avançam mesmo com `Debug` ligado.
- **O2 (Baixa — `godot/Scripts/ProgramMemoryTab.cs:121`):** na aba `Programa (PM)`, a coluna `End.` alterna apenas entre decimal e `0xXX` (não exibe binário quando `Base global = Binário`). Na `RAM`, a grade permanece em hex 2 dígitos conforme `SPEC §8` e cabeçalho/rodapé seguem a base global.
- **O3 (Baixa — `godot/Scripts/CpuRegsInspectorTab.cs:362`, `FullStateTab.cs:133`, `SimulatorHost.cs:313`):** se a opção legada `SimulatorOptions.R0LatchesResult` (desligada por padrão e não exposta na UI) for ligada por código, o núcleo registra `RegisterWrite.R0Latched = true`, mas a UI ainda não destaca `R0` como escrito reflexamente.
- **O4 (Informativa — `README.md:15`):** a lista de documentação no `README.md` menciona `AUDITORIA_M2.md` e não cita `AUDITORIA_FINAL.md` (criada nesta etapa somente leitura).
- **O5 (Limite de ambiente — Godot 4.7.2 GUI e exportação):** a compilação completa (`Godot.NET.Sdk/4.7.2`) e os **202/202** testes xUnit passaram na VM Linux, mas a execução visual da cena (`godot/project.godot`) e a geração de binários via `scripts/export_desktop.sh` requerem o Editor e *Export Templates* do Godot 4.7.2 (.NET) na máquina local do usuário.
