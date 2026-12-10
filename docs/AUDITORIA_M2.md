# Auditoria M2R — Núcleo (`Wwpu.Core`) e Assembler (`Wwpu.Tests`)

- **Escopo:** revisão **somente leitura** de `src/Wwpu.Core/` (11 arquivos `.cs` + `.csproj`) e `tests/Wwpu.Tests/` (8 arquivos `.cs` + `.csproj`) contra `docs/SPEC.md` e `docs/DECISOES.md`.
- **Veredito:** **APROVADO PARA M3** — **0 divergências críticas**, **0 médias**, **4 divergências baixas** e **3 notas de integração/cobertura (D5)**. Nenhum código foi editado durante esta auditoria.
- **Evidências:** `dotnet test WwpuMiniSimulator.sln --nologo -v q` com **171/171** testes passando (`0` erros, `0` avisos); **0** dependências do Godot em `src/Wwpu.Core/`.

---

## Tabela de Conformidade contra `docs/SPEC.md`

| Seção da SPEC | Arquivos auditados | Status | Observações |
|---|---|---|---|
| **§1 Arquitetura e Variantes** | `Wwpu.Core.csproj`, `CpuVariant.cs`, `WwpuCpu.cs` | Conforme | `net8.0`, `Nullable=enable`, PM 256×16, RAM 128×8, PC 8 bits (`& 0xFF`), 8 GPRs, IN 1..5 / OUT 1..6 independentes, variantes `Normal`/`Gpu`/`Network`. |
| **§2 ISA (23 opcodes)** | `Isa.cs`, `WwpuCpu.cs` | Conforme | Opcodes `00000..10110` exatos; aritmética mod 256; `255 - x` em `NAND/NOR/XNOR`; `IN`/`OUT` usam campo `A` como porta; `STRX/LODX` restritos à variante `Network`. |
| **§3 Flags, ALU e `BRC`** | `Alu.cs`, `CpuFlags.cs` | Conforme | `OF = bit 8` (`q`), `PF = bit 7` (`r`), `ZF = (r == 0)`, `!OF`/`!ZF`; `SUB/SUI` com borrow no bit 8; lógicas `OF = 0`; `NF = !PF` isolado em `Alu.ComputeNf()` com `TODO`; seletores `BRC` `1..6` (`0` e `7` reservados). |
| **§4 Modos `CFG`** | `CfgMode.cs`, `WwpuCpu.cs`, `SimulatorOptions.cs` | Conforme | Bits `0..6` e bit `7` reservado; precedência `RomMode + RCWCRAM`, `SafeMode` pré-saturação (incl. `SUB/SUI` e com `FlagsLock`), `ZeroReg` preservando byte interno de `R0`, `IgnoreJMPs`, `R0LatchesResult`. |
| **§5 Codificação e Assembler** | `Isa.cs`, `Assembler.cs`, `Disassembler.cs`, `HexLoader.cs` | Conforme | Layout de 16 bits centralizado em `Isa.cs`; assembler 2 passos (case-insensitive, `;`, rótulos, `.define`, dec/`0x`/`0b`, erros com linha, mapa linha↔endereço, 256 palavras); desmontador com round-trip; `.hex`. (Ver D3.) |
| **§6 Contrato `Step()`/`StepTrace`** | `StepTrace.cs`, `WwpuCpu.cs` | Conforme | Registros imutáveis completos (`Cycle`, `PcBefore/After`, `Word`, `Decoded`, `Alu`, `RegisterReads/Write`, `Ram`, `Port`, `Gpu` placeholder, `BranchTaken`, `FlagsBefore/After`, `CfgBefore/After`, `HaltedAfter`, `Warnings`). (Ver D2.) |
| **§9 Testes Obrigatórios A7** | `CpuA7Tests.cs`, `AssemblerTests.cs` | Conforme | Todos os 15 casos obrigatórios implementados e passando (ver D5a). |

---

## Divergências e Observações Encontradas

### Baixas (não bloqueantes)
- **D1 — `src/Wwpu.Core/WwpuCpu.cs:219-223` (`UndefinedOpcodeActsAsNop = false`):**
  Quando a opção não padrão `UndefinedOpcodeActsAsNop = false` entra em ação, `_halted` é marcado como `true`, mas `ctx.NextPc` permanece `(_pc + 1) & 0xFF` em vez de manter `_pc` na instrução que parou a CPU como faz `Opcode.Hlt` (`WwpuCpu.cs:320`, `DECISOES.md §5`).
- **D2 — `src/Wwpu.Core/WwpuCpu.cs:407-413` e `StepTrace.cs:21, 76` (`R0LatchesResult = true`):**
  Com a opção legada `R0LatchesResult = true` (desligada por padrão) e `ZeroReg = false`, a cópia secundária em `_registers[0]` altera `R0` sem ser registrada no `StepTrace` (que expõe apenas um único `RegisterWrite`). No M4, a UI não destacaria a escrita reflexa em `R0` caso essa opção seja habilitada.
- **D3 — `src/Wwpu.Core/Assembler.cs:731-740` (`.define` com hex ≥ `0x80000000`):**
  Em `TryParseIntegerLiteral`, `int.TryParse(clean, NumberStyles.AllowHexSpecifier, ...)` interpreta literais hex de 32 bits entre `0x80000000` e `0xFFFFFFFF` como inteiros negativos (ex.: `.define X 0xFFFFFFFF` grava `-1`). Não produz código errado porque `TryResolveValue` (`706-711`) valida `min..max` antes de emitir instrução, mas viola a rejeição de negativos na diretiva `.define`.
- **D4 — `docs/DECISOES.md:13` (referência documental):**
  A tabela `B5` cita `CpuState.cs`, arquivo que não existe no projeto (o estado reside em `WwpuCpu.cs` e `CpuSnapshot` em `StepTrace.cs`).

### Observações de Cobertura e Integração M3–M4 (**D5**)
- **D5a (`tests/Wwpu.Tests/CpuA7Tests.cs:122-133`):** `A7_PortComesFromSelectorField_NotRegisterContent` valida o caso 12 para `OUT`, mas não exercita o caso espelho em `IN` (a implementação em `WwpuCpu.cs:271` usa `d.Port` corretamente).
- **D5b (`src/Wwpu.Core/StepTrace.cs:104-105`):** `CpuSnapshot.Inputs` (tamanho 6) e `Outputs` (tamanho 7) são arrays 1-based cujo índice `0` não representa porta física; a UI (M3/M4) deve iterar apenas `1..5` e `1..6`.
- **D5c (`src/Wwpu.Core/WwpuCpu.cs:56`):** Após `Reset()`, `_flags = default` deixa `PF = 0` e `NF = 0` simultaneamente até a primeira instrução ALU (coerente com `B3`; esperado nos LEDs da UI no M4).

---

## Ações Recomendadas (para correção pontual antes do M8)
1. Ajustar `ctx.NextPc = _pc` em `WwpuCpu.cs:222` quando `UndefinedOpcodeActsAsNop == false` (D1).
2. Avaliar expor escrita reflexa em `R0` no `StepTrace` caso `R0LatchesResult` venha a ser exposta na UI (D2).
3. Validar `value >= 0` ou usar `uint`/`long` no branch `0x` de `Assembler.TryParseIntegerLiteral` (D3).
4. Atualizar referência `CpuState.cs` → `WwpuCpu.cs` em `docs/DECISOES.md:13` (D4) e adicionar caso `IN` em `CpuA7Tests` (D5a).
