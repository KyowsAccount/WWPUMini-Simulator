# WWPU Mini: Architecture, Instruction Semantics, and Peripheral Variants

**Whiskworks Processing Unit**
Technical preprint, Version 1.0, 16 November 2026
**ZeroFlagged**, creator and designer. Independent computational redstone project. Member of the Open Redstone Engineers community.

> **Nota da transcrição:** este arquivo é a transcrição em texto do PDF `WWPU_Mini_Technical_Report.pdf` (v1.0, 16/11/2026), feita para ser usada onde o PDF não é aceito. O conteúdo é o mesmo, sem cabeçalhos e rodapés de página. As equações foram reescritas em texto simples com símbolos Unicode; os números das equações e das tabelas foram mantidos. As figuras não são transcritas: a Figura 1 (diagrama funcional) está descrita em texto na seção 2.1, e as Figuras 2 a 5 (fotos da construção, Apêndice A) só aparecem como legenda. Onde o original diz que algo está em aberto, o texto continua dizendo isso.

## Abstract

The WWPU Mini is an educational eight-bit processor built in Minecraft using computational redstone. Its Harvard organization separates a 256-word, sixteen-bit program memory from a 128-byte data memory and provides eight general-purpose registers without an instruction pipeline. This report consolidates the processor's twenty principal instructions, its separate zero-opcode no-operation behavior, its configuration modes, and two peripheral-oriented variants. A mathematical model distinguishes byte-valued architectural data from the ALU's ninth output bit and preserves the project's unconventional flag names: OF observes bit eight under zero-based indexing, while PF observes bit seven. The report describes register-field reuse for immediate arithmetic and port selection, the effects of flag locking, read-only memory operation, forced-zero memory access, and overflow saturation. The GPU variant connects the unfinished 4BAGP subsystem through port-mapped I/O and exposes fourteen documented commands. The Network variant adds register-indirect memory operations, although the intended network system was not completed. Architectural facts, mathematical consequences, and unresolved implementation details are identified separately. The resulting specification supports documentation, future simulator development, and targeted verification without claiming a completed GPU, a working network, or experimental results that have not been measured.

**Keywords:** computer architecture; computational redstone; eight-bit CPU; Harvard architecture; instruction set; port-mapped I/O; graphics buffers; register-indirect addressing.

*Document type: creator-grounded engineering description. Academic preprint styling inspired by the previous project document; not an official SIAM template or an arXiv submission.*

## Contents

1. Project identity and scope
2. Architectural organization
3. Mathematical abstraction
4. ALU and status semantics
5. Instruction set and encoding
6. Configuration modes
7. Port-mapped input and output
8. The unfinished 4BAGP graphics subsystem
9. The Network variant
10. Timing and programming examples
11. Verification plan and remaining boundaries
- A. Construction photographs
- B. Open details for a bit-exact specification
- C. Change record from the earlier documentation

**Reading guide.** Sections 1–3 define the machine and its abstraction. Sections 4–7 describe instruction behavior, flags, configuration, and I/O. Sections 8–9 distinguish the unfinished GPU and Network variants. Sections 10–11 provide derived performance relationships and a verification plan. Appendix A preserves the supplied construction photographs; Appendix B records the remaining questions needed for a bit-exact implementation.

---

## 1 Project identity and scope

WWPU stands for *Whiskworks Processing Unit*; Whiskworks was the creator's former Minecraft name. The WWPU Mini was designed by ZeroFlagged as a compact, inspectable computing system implemented with redstone. The project makes instruction decoding, arithmetic, state storage, and peripheral communication tangible: a program manipulates signals in an explicitly constructed digital machine rather than merely animating a processor diagram. [1, 2]

The creator is a member of Open Redstone Engineers (ORE). ORE describes its community as focused on computational redstone, providing relevant context for the project's interest in digital logic and processor design [4]. Community membership is part of the creator's background; authorship of the WWPU Mini belongs to ZeroFlagged.

### 1.1 Three variants, one architectural baseline

**Table 1: Variant boundaries reported by the creator. The instruction count excludes the separately described NOP.**

| Variant | Principal instructions | Additional capability | Reported status |
|---|---|---|---|
| Normal | 20 | General-purpose port I/O; no integrated GPU | Baseline CPU build |
| GPU | 20 | 4BAGP on reserved input/output ports | GPU integration unfinished |
| Network | 22 | STRX and LODX for register-indirect memory access | Intended network not made functional |

The GPU variant introduces peripheral commands, not additional CPU opcodes. The Network variant adds two CPU instructions so software can traverse memory using an address held in a register. It does not establish that packets, arbitration, acknowledgements, or an interrupt protocol were completed. Those mechanisms are outside the confirmed scope.

### 1.2 Evidence and interpretation

This report prioritizes the creator's current explanations over the earlier spreadsheet and derivative documentation [1, 2, 3]. A *reported property* describes the design as supplied; a *derived property* follows mathematically from that description; a *verification target* is a test to perform, not a passed test. The construction screenshots document labels and visible hardware. They do not establish correct execution of every command.

## 2 Architectural organization

The baseline is a non-pipelined Harvard processor. Program memory and data memory are separate address spaces: a program-word address and a RAM-byte address with the same numerical value identify different storage locations. This distinction permits instruction fetches and data accesses to use different memory structures; it does not, by itself, specify that they happen simultaneously.

**Table 2: Baseline parameters retained from the project specification, with current corrections.**

| Property | Specification |
|---|---|
| Data path | 8-bit architectural data |
| ALU output observation | Eight result bits plus the ninth bit used by OF |
| General-purpose registers | 8 registers, each 8 bits; simulated dual read |
| Program memory | 256 words × 16 bits = 512 bytes |
| Data memory | 128 locations × 8 bits = 128 bytes |
| Program counter | 8 bits; 256 representable word addresses |
| Instruction word | 16 bits, including a 5-bit opcode |
| Principal instruction set | 20 instructions; 22 for the Network variant |
| No-operation encoding | 00000; separate from the twenty principal instructions |
| Pipeline | None |
| Clock period | Approximately 7 s, according to the creator's recollection |
| I/O | Port-mapped; 5 inputs and 6 outputs, each with an 8-bit data path |
| Configuration | Eight mode bits; seven named, bit 7 reserved |

### 2.1 Control and data paths

The program counter selects a program-memory word. The instruction decoder interprets the opcode and fields, selects register operands, chooses an ALU or transfer operation, and enables the appropriate state update. The status register feeds branch-condition selection. RAM and I/O provide additional sources and destinations for byte-valued data.

**Figure 1 (descrição em texto): Functional architecture.** Blocos conceituais: *Program counter* (endereço de 8 bits), *Program memory* (256 × 16 bits), *Decoder* (roteamento do opcode e dos campos), *Register file* (8 × 8 bits; leituras A e B e escrita), *ALU* (resultado de 8 bits mais o nono bit), *Status / CFG* (flags e controle de modos), *Data RAM* (128 × 8 bits), *I/O ports* (bancos selecionados por direção; saídas OUT 2–6 e entrada IN 1 ligadas à 4BAGP) e *4BAGP* (variante GPU; incompleta). Setas sólidas representam dados ou endereços (endereço, instrução, operandos, resultado/escrita de volta, acesso à RAM, dados de registrador); setas tracejadas representam dependências de controle e status selecionadas (status da ALU, condições, controles decodificados). Legenda original: *"Conceptual functional view. Omitted multiplexers and control wires are not implied to be absent."* Os blocos e rotas são conceituais, não uma netlist reconstruída em nível de portas. As conexões da GPU valem somente para a variante GPU.

The terms *fetch*, *decode*, *execute*, and *writeback* describe logical responsibilities here. They are not pipeline stages. A non-pipelined design may still use internal phases or more than one clock cycle per instruction; the current evidence does not provide a verified instruction-by-instruction cycle schedule.

### 2.2 Storage and address widths

For *N* independently selectable entries, the minimum binary selector width is

```
w(N) = ⌈log2 N⌉                                        (2.1)
```

Eight registers require three selector bits, 128 RAM locations require seven address bits, and 256 program words require eight address bits. The stated capacities imply

```
C_GPR = 8 × 8   = 64 bits   = 8 bytes                  (2.2)
C_RAM = 128 × 8 = 1024 bits = 128 bytes                (2.3)
C_PM  = 256 × 16 = 4096 bits = 512 bytes               (2.4)
```

The three storage blocks total 648 bytes. This is a capacity sum, not the size of a unified address space, and excludes the PC, flags, configuration, peripheral state, and internal latches. If any instruction consumes an extra program word, the number of complete instructions that fit can be smaller than 256.

## 3 Mathematical abstraction

### 3.1 Data and architectural state

Let B8 = {0, 1, ..., 255} denote the possible values of an eight-bit data word. For x ∈ B8, use zero-based bit indices:

```
x = Σ_{i=0..7} x_i · 2^i,   x_i ∈ {0, 1}              (3.1)
```

Consequently, the creator's "eighth bit" is x_7, and the "ninth bit" of an extended ALU result is bit 8. This indexing convention prevents an off-by-one ambiguity in the flag definitions.

An instruction-boundary abstraction is

```
S = (p, R, M, F, C, h),
R : {0..7}   → B8,
M : {0..127} → B8,                                     (3.2)
```

where p ∈ B8 is the PC, R is the register array, M is RAM, F is the observable flag state, C ∈ {0,1}^8 is the configuration vector, and h is a logical halted state. Program memory is a separate map

```
P : {0..255} → {0..65535}                              (3.3)
```

The notation F does not prescribe a physical number of flip-flops: complemented conditions may be derived combinationally. Likewise, h describes the observable halted condition without asserting that the build contains a dedicated halt register.

For a decoded instruction I, environmental input u, and output event o, the behavioral relation is

```
(S', o) ∈ T(S, I, u)                                   (3.4)
```

A relation is used instead of a fully specified transition function because reset values, some mode interactions, and parts of the encoding remain open. Once those details are fixed, a deterministic simulator can implement the applicable transition for each instruction.

### 3.2 Byte arithmetic and result selection

The ordinary eight-bit arithmetic results are modeled by

```
add8(a, b) = (a + b) mod 256,
sub8(a, b) = (a − b) mod 256.                          (3.5)
```

For example, the byte result of 250 + 10 is 4. Saturation is a separate configuration effect; it must not be folded into the default addition definition.

For raw ALU output q ∈ {0, ..., 511}, define

```
r = q mod 256,
c = ⌊q / 256⌋.                                         (3.6)
```

Here r is the raw byte result and c is the ninth output bit. For ordinary addition, q = a + b. The exact ninth-bit behavior of subtraction and logical operations must be read from the implemented ALU; the project defines OF by that signal, independently of the instruction name.

## 4 ALU and status semantics

The ten ALU instructions comprise four arithmetic operations and six bitwise operations. Eight use two register sources and a separate register destination. ADI and SUI reuse the register-A selector as the write destination, avoiding another explicit destination field.

### 4.1 Bitwise operations

For a, b ∈ B8, AND, OR, and XOR operate independently on each pair of corresponding bits. Their complemented forms invert only the eight result bits:

```
NAND8(a, b) = 255 − (a & b),                           (4.1)
NOR8(a, b)  = 255 − (a | b),                           (4.2)
XNOR8(a, b) = 255 − (a ⊕ b).                           (4.3)
```

The explicit eight-bit width matters when translating these operations to a language whose bitwise complement uses a wider integer type.

### 4.2 Project-specific flags

The creator's definitions are preserved even where their names differ from conventional signed-arithmetic terminology:

```
OF = q_8 = c,
PF = r_7.                                              (4.4)
```

Thus PF is one for raw byte results 128–255 and zero for results 0–127. Its name is *Positive* in the project; it is not a standard "signed value greater than zero" predicate. Under a conventional two's-complement interpretation, a set bit 7 would instead mark a negative value.

The earlier specification also names ZF, !ZF, !OF, and NF. It defines the zero condition and complemented conditions as

```
ZF  = 1{r = 0},
¬ZF = 1 − ZF,
¬OF = 1 − OF.                                          (4.5)
```

These describe the ordinary unsaturated observation. The physical definition of NF is not re-established by the latest correction; it must not be silently replaced by the complement of PF or by a conventional sign flag.

In particular, conventional signed overflow for 127 + 1 is not the WWPU Mini OF condition. Calling OF "signed overflow" would change the machine's meaning.

**Table 3: Derived addition examples with SafeMode off and flag updates enabled. These are arithmetic expectations, not hardware measurements.**

| a | b | a + b | r | OF | PF | Interpretation |
|---|---|---|---|---|---|---|
| 127 | 1 | 128 | 128 | 0 | 1 | Bit 7 set without a ninth bit |
| 255 | 1 | 256 | 0 | 1 | 0 | Ninth bit set; byte wraps to zero |
| 250 | 10 | 260 | 4 | 1 | 0 | Carry with a nonzero wrapped result |
| 200 | 0 | 200 | 200 | 0 | 1 | PF follows the bit, not signed positivity |

### 4.3 Flag-update control

Only the ten ALU instructions update the status register, and FlagsLock disables those updates. The high-level rule is

```
F' = Φ(q)   if I ∈ I_ALU ∧ C_1 = 0,
F' = F      otherwise,                                 (4.6)
```

where Φ denotes the actual implemented flag-generation logic. The subset in Eq. (4.4) is known. NF and the interaction between saturation and flag observation remain to be verified. Locking stored flags does not automatically imply that the combinational ninth-bit signal becomes zero.

## 5 Instruction set and encoding

### 5.1 Opcode allocation

The normal processor has twenty *principal* instructions, encoded from 00001 to 10100. The creator separately assigns 00000 to NOP. Therefore there are 21 described baseline opcode behaviors when NOP is included in the count. This resolves the apparent difference without changing the creator's twenty-instruction naming convention.

**Table 4: Baseline instruction reference.** Ra, Rb, Rd mean register contents; a, b, d mean selectors. Forms are descriptive assembly notation, not a verified assembler grammar.

| Instruction | Opcode | Operands / logical effect | Description |
|---|---|---|---|
| NOP | 00000 | No operation | Zero encoding, outside the twenty principal instructions. Exact fetch timing remains unspecified. |
| ADD | 00001 | Rd ← Ra + Rb | Eight-bit addition; flags eligible to update. |
| SUB | 00010 | Rd ← Ra − Rb | Eight-bit subtraction; flags eligible to update. |
| AND | 00011 | Rd ← Ra & Rb | Bitwise conjunction. |
| OR | 00100 | Rd ← Ra \| Rb | Bitwise disjunction. |
| XOR | 00101 | Rd ← Ra ⊕ Rb | Bitwise exclusive OR. |
| ADI | 00110 | Ra ← Ra + k | Immediate addition; register A is also the destination. |
| SUI | 00111 | Ra ← Ra − k | Immediate subtraction; register A is also the destination. |
| NAND | 01000 | Rd ← NAND8(Ra, Rb) | Eight-bit complemented AND. |
| NOR | 01001 | Rd ← NOR8(Ra, Rb) | Eight-bit complemented OR. |
| XNOR | 01010 | Rd ← XNOR8(Ra, Rb) | Eight-bit complemented XOR. |
| STR | 01011 | M[m] ← Ra | Store a byte to a direct RAM address, subject to RAM modes. |
| LOD | 01100 | Ra ← M[m] | Load a byte from a direct RAM address, subject to RAM modes. |
| IN | 01101 | Rd ← I_in[a] | A-selector field selects the input port; write selector selects the destination. |
| OUT | 01110 | I_out[a] ← Rb | A-selector field selects the output port; register B supplies data. |
| JMP | 01111 | p ← t | Unconditional jump unless IgnoreJMPs is enabled. |
| BRC | 10000 | If condition, p ← t | Conditional branch using stored status; ignored when IgnoreJMPs is enabled. |
| LDI | 10001 | Ra ← k | Load an eight-bit immediate. |
| MOV | 10010 | Rd ← Ra | Copy a byte between registers. |
| HLT | 10011 | Halt execution | Resume and reset behavior are not fully specified. |
| CFG | 10100 | Configure mode/state | Select one of the configuration behaviors in Section 6. |

All arithmetic effects in Table 4 use eight-bit results and the applicable mode rules. The twenty principal instructions comprise ten ALU, two RAM, two I/O, three control-flow/halt, one immediate-load, one register-copy, and one configuration instruction. Instructions outside the ALU group preserve stored flags.

### 5.2 Field budgets and reuse

Each instruction word has eleven non-opcode bits because 16 − 5 = 11. With eight registers, representative budgets are

```
three-register ALU:           5 + 3 + 3 + 3 = 14      (5.1)
register plus RAM address:    5 + 3 + 7     = 15      (5.2)
register plus 8-bit immediate: 5 + 3 + 8    = 16      (5.3)
```

These are feasibility calculations, not bit-position assignments. They do not establish endianness or unused-bit behavior. Reusing selector A for both the source and destination of ADI/SUI makes an eight-bit immediate fit exactly. An additional independent three-bit destination would require 19 bits. The actual immediate width for those two instructions was not explicitly restated; only LDI's eight-bit immediate is explicit in the original specification.

### 5.3 Branch targets and program length

The older spreadsheet marks JMP and BRC as fetching a next program-memory word. The current clarification does not confirm how that word is used. A second-word target is therefore retained as a historical encoding possibility, not asserted as settled hardware behavior.

For instruction length ℓ(I) in program words and branch predicate β, a conceptual next-PC rule is

```
p' = t          if jump, or branch with β = 1, and C_4 = 0,
p' = p + ℓ(I)   for ordinary continuation,            (5.4)
```

within valid addresses. The treatment of overflow beyond address 255, unused opcodes, and continuation past a disabled jump's possible extension word remains unspecified. Program loading and reset are also outside the verified encoding contract.

## 6 Configuration modes

**Table 5: Creator-defined modes of CFG.** Bit numbers refer to configuration state, not to instruction-word positions.

| Bit | Mode | Reported behavior when enabled |
|---|---|---|
| 0 | ZeroReg | Disable normal read/write access to register 0; described as providing a zero source. |
| 1 | FlagsLock | Preserve the stored flags instead of accepting ALU updates. |
| 2 | Debug | Operate the CPU step by step. |
| 3 | RomMode | Treat data RAM as read-only memory. |
| 4 | IgnoreJMPs | Ignore branches and jumps in the instruction decoder. |
| 5 | RCWCRAM | RAM reads return zero and RAM writes write zero. |
| 6 | SafeMode | Saturate an overflowing ALU result to 255. |
| 7 | Reserved | No assigned behavior. |

### 6.1 Register zero and step control

ZeroReg is described both as making R0 a zero source and as preventing it from being read or written. These statements establish that software cannot use R0 as ordinary writable storage while the mode is enabled. They do not completely determine whether selecting R0 actively drives zero, disables its read path in favor of a separate zero source, or leaves a disconnected output whose value is defined elsewhere. This report preserves the intended zero-source role without assigning an unverified electrical mechanism. It also does not assume that enabling the mode erases the underlying stored byte.

Debug enables step-by-step operation. Whether a step advances a clock edge, an internal phase, or an entire instruction remains to be recorded. This distinction matters particularly for memory operations and any instruction requiring an extra program word.

### 6.2 RAM access modes

With RomMode enabled and RCWCRAM disabled, reads use the ordinary RAM contents and writes do not modify them. With RCWCRAM enabled and RomMode disabled, the stated interface behavior is

```
read(m)     = 0,
write(m, v) : M'[m] = 0.                               (6.1)
```

No global erasure of all 128 bytes is implied. The name "Read Clear" alone is insufficient to establish whether a read also clears the addressed storage cell; the creator explicitly confirms the zero-valued read and write behavior, while this additional storage side effect remains open. If RomMode and RCWCRAM are simultaneously enabled, precedence between write inhibition and zero-write behavior must be tested.

### 6.3 Saturation

Let s = C_6 indicate SafeMode. The stated destination-value rule can be expressed using the raw ninth bit as

```
w(q, s) = 255          if s = 1 ∧ q_8 = 1,
w(q, s) = q mod 256    otherwise.                      (6.2)
```

For addition, this is unsigned upper saturation: 250 + 10 writes 255 rather than 4. It is not signed saturation to 127. Whether the circuit's saturation control uses the raw ninth bit or a stored OF signal must still be confirmed, especially under FlagsLock. Equation (6.2) states the intended overflow-triggered behavior; it is not a claim about the physical signal tap.

Similarly, PF and ZF may observe the raw result or the post-saturation value depending on wiring. For 255 + 1, these choices distinguish raw zero from saturated 255. This report intentionally does not assign the unconfirmed mode interaction.

## 7 Port-mapped input and output

### 7.1 Selector routing

The I/O mechanism reuses instruction fields. During OUT, the field normally used to select register A is routed to the output-port decoder, while register B supplies the byte to transmit. During IN, that A-selector field selects an input port and the register-write selector selects the destination. Register B is not enabled for this input transfer. A direction-selection mechanism prevents the input port bank from being activated by OUT and the output bank from being activated by IN.

For selector values a, b, d, the ordinary transfer semantics are

```
OUT : o = (writePort, a, R[b]),                        (7.1)
IN  : R'[d] = u[a].                                    (7.2)
```

The port index is carried by the redirected *selector field*; it is not the value stored in R[a]. Thus choosing field value 3 selects port 3 regardless of the contents of register 3. The current hardware description supersedes the ambiguous older assembly spelling `OUT Rb, Port (Ra)`. Until an assembler grammar is supplied, the equations are the precise reference for routing.

### 7.2 GPU-variant port allocation

The creator calls these the "first four bits." If that means bits 0–3, the extraction is v mod 16. This is the natural software convention, but physical lane order and upper-nibble handling are not asserted as verified. The current map (Table 6, in Section 8) supersedes the earlier table that placed the GPU instruction on output 2.

Writing coordinates and then a command is a useful conceptual transaction, but exact triggering, busy/ready behavior, repeated-command handling, and CPU/GPU timing have not been supplied for the current build. No fixed GPU latency is claimed.

## 8 The unfinished 4BAGP graphics subsystem

4BAGP expands to *4-bit Bresenham Algorithm Graphics Processor*. The original concept used integer line rasterization and separate output buffers. The latest supplied command list contains fourteen commands and does not retain a separately named BSR command. The historical name therefore does not establish which current command, if any, executes a completed Bresenham datapath.

**Table 6: Current GPU connection map.** Input and output port numbers belong to separate direction-selected banks.

| Direction | Port | Assignment | Width / role |
|---|---|---|---|
| Input | 1 | GPU return data | Legacy map identifies pixel data; complete command-specific return format unresolved |
| Input | 2–5 | General-purpose | Available for other uses |
| Output | 1 | General-purpose | Available for other uses |
| Output | 2 | x1 | Four designated data bits |
| Output | 3 | x0 | Four designated data bits |
| Output | 4 | y1 | Four designated data bits |
| Output | 5 | y0 | Four designated data bits |
| Output | 6 | GPU instruction | Four designated data bits |

### 8.1 Coordinates, buffers, and displays

Four-bit coordinates represent 0, ..., 15 on each axis. They define an addressable coordinate domain of

```
D = {0..15} × {0..15},   |D| = 256.                    (8.1)
```

This implies a 16×16 coordinate grid; it is not an independent measurement of the physical display. If one on/off bit is stored per coordinate, one logical image requires 256 bits, or 32 bytes. A separate front image and buffer would require 64 bytes for pixel state alone. These are conditional capacity calculations, excluding decoders, latches, character storage, and number-display circuitry.

The command descriptions distinguish a video buffer from a screen, a character buffer from a character display, and a number display. In the abstract buffer model,

```
B_video[x, y] ← d,
D_screen ← B_video                                     (8.2)
```

represent a buffered pixel update and a subsequent display transfer. The second assignment models the intended visible effect, not a proof of atomic transfer, pointer swapping, or a destructive move. The same distinction applies to the character buffer and character display.

### 8.2 Current command inventory

Table 7 follows the creator's current order and the supplied construction labels. Its row numbers indicate *list order only*; binary command values were not supplied and must not be inferred from those numbers.

**Table 7: Fourteen documented GPU commands; operational completion is not claimed.**

| No. | Name | Reported function | Operand / interpretation boundary |
|---|---|---|---|
| 1 | DRW | Draw pixel(s) in the video buffer; photographed label says "draw pixel in bff." | Exact primitive and its distinction from PND remain unresolved; no automatic assignment of line drawing. |
| 2 | CHR | Set a character in the character buffer. | Uses character-oriented operand interpretation; code format and placement fields unresolved. |
| 3 | NMB | Show a number on the number display. | Numeric encoding and operand assembly unresolved. |
| 4 | MBS | Move video-buffer content to the screen. | Screen-buffer transfer; copying versus other transfer mechanics unresolved. |
| 5 | MBC | Move character-buffer content to the character display. | Character-buffer transfer. |
| 6 | CSC | Clear the screen. | Screen clear target. |
| 7 | CSB | Clear the video buffer. | Buffer clear target. |
| 8 | CCH | Clear the character display. | Character-display clear target. |
| 9 | CCB | Clear the character buffer. | Character-buffer clear target. |
| 10 | CNB | Clear the number display. | Number clear target. |
| 11 | PXD | Obtain pixel data. | Pixel location, return-bit placement, and timing require confirmation. |
| 12 | NMD | Obtain number-display data. | Return format and route require confirmation. |
| 13 | CEV | Clear everything in the GPU's intended clear scope. | Exact affected displays, buffers, and other state unresolved. |
| 14 | PND | Draw a single point in the video buffer. | Current creator spelling is PND; photographed label reads PNT. |

### 8.3 Generalized operand roles

The earlier GPU notes name coordinate/value fields x0, y0, x1, y1, a one-bit pixel value, and command-associated Clear and Push controls [3]. The creator explains that operand names are generalized across targets: Clear can address different clear operations, Move Buffer can refer to different buffers, and Display can refer to different displays.

Accordingly, a field's semantic role depends on the command. A nibble used as a coordinate for a pixel operation may instead participate in a character or number operation. The historical notes associate Clear and Push with two-bit prefixed operands, but their current packing and connection to the four-bit command port are unconfirmed. The report retains these names as design vocabulary rather than treating an obsolete format as current machine code. There is no confirmed dedicated pixel-data output port in the corrected CPU map; how pixel state and generalized controls are encoded still requires a field map.

### 8.4 Bresenham as the original design basis

An integer line-rasterization model explains the original 4BAGP concept. For endpoints (x0, y0) and (x1, y1), define

```
dx = |x1 − x0|,
dy = −|y1 − y0|,                                       (8.3)

sx = 1 if x0 < x1, else −1,
sy = 1 if y0 < y1, else −1,                            (8.4)

e = dx + dy.                                           (8.5)
```

Starting at (x0, y0), emit the current pixel; stop if it equals the endpoint; otherwise compute e2 = 2e. If e2 ≥ dy, update e ← e + dy and x ← x + sx. If e2 ≤ dx, update e ← e + dx and y ← y + sy. Both decisions use the same saved e2 and may both occur in an iteration.

For this conceptual algorithm the number of emitted pixels, including both endpoints, is

```
N_pixels = max(|x1 − x0|, |y1 − y0|) + 1 ≤ 16.         (8.6)
```

Four-bit coordinate storage does not imply four-bit internal arithmetic: signed differences, accumulated error, and doubled error need separately justified widths. This algorithm is included as mathematical background to the project's intended graphics function, not as verified current command semantics or evidence that the GPU was finished.

## 9 The Network variant

### 9.1 Register-indirect RAM access

The Network variant introduces STRX and LODX. Let Rj contain a valid RAM address m ∈ {0, ..., 127}. The intended abstract effects are

```
STRX : M[Rj] ← Rs,                                     (9.1)
LODX : Rd ← M[Rj].                                     (9.2)
```

These equations specify roles, not the final assembly argument order. The extension permits an address to change during execution, so a loop can increment an address register and access the next RAM byte without replacing a direct-address operand in program memory.

```
; Conceptual traversal, not verified assembler syntax:
; address_register contains a valid RAM address.
LODX destination, [address_register]
ADI address_register, 1
; Repeat with the updated address as required.
```

Nothing in the current description establishes automatic post-increment inside LODX or STRX. The increment is therefore shown as a separate operation. Values 128–255 in an eight-bit address register need an explicit policy: masking, rejection, or another behavior cannot be assumed.

### 9.2 Completion boundary

The creator reports that the intended network was not made functional. The extension is documented for its memory-addressing purpose; the report does not assign a completed packet format, link layer, delivery guarantee, device discovery mechanism, or interrupt facility. The two opcodes and their exact fields remain to be recorded. Counting them as instructions 21 and 22 is a project inventory statement, not proof that their binary opcodes are decimal 21 and 22.

## 10 Timing and programming examples

### 10.1 Clock versus instruction throughput

For a nominal period T_clk ≈ 7 s,

```
f_clk = 1 / T_clk ≈ 0.142857 Hz.                       (10.1)
```

This number is derived from the remembered clock setting, not measured from the current world. If instruction i takes c_i clock cycles, then a sequence of n completed instructions has

```
CPI    = (Σ_{i=1..n} c_i) / n,
T_exec = T_clk · Σ_{i=1..n} c_i,
IPS    = f_clk / CPI.                                  (10.2)
```

Only under the explicit assumption CPI = 1 does throughput equal approximately 0.143 instructions per second. Debug pauses, stalls, peripheral waiting, and the final halted interval must be excluded or reported separately when measuring execution time.

### 10.2 Minimal arithmetic example

The following uses the descriptive syntax of the earlier ISA document, with SafeMode and FlagsLock disabled and ordinary access to registers 1–3:

```
LDI R1, 127
LDI R2, 1
ADD R1, R2, R3
HLT
```

The expected byte result is R3 = 128, with OF = 0, PF = 1, and ZF = 0. HLT preserves the stored flags. This is a compact discriminating example: a simulator that sets OF on conventional signed overflow would incorrectly produce OF = 1.

An immediate arithmetic example is `LDI R1, 10` followed by `ADI R1, 1`: the register-A selector identifies both the source and the destination, yielding R1 = 11. No independent destination register is encoded by this notation.

## 11 Verification plan and remaining boundaries

### 11.1 Targeted tests

Table 8 separates known expected values from observations that would resolve open wiring details. Tests should run with all unrelated modes disabled before combinations are explored.

**Table 8: Recommended checks. No hardware execution or pass result is asserted in this report.**

| Area | Stimulus | Observation / purpose |
|---|---|---|
| PF versus signed naming | Add 127 + 1 | Byte 128, OF = 0, PF = 1 |
| Ninth-bit overflow | Add 255 + 1, normal modes | Byte 0, OF = 1, PF = 0, ZF = 1 |
| Saturation | Add 250 + 10, SafeMode on | Destination 255; record actual flag tap behavior |
| Flag lock | Establish flags, lock, change ALU result | Stored flags unchanged; inspect raw versus stored overflow use |
| ROM mode | Attempt store, then read same RAM address | Prior contents preserved with RCWCRAM off |
| Forced-zero memory | Read nonzero cell; store nonzero byte | Returned value 0; stored write value 0; separately inspect read-clear side effect |
| I/O direction | Execute IN and OUT with same selector | Only the selected direction bank enabled |
| Port selection | Change contents of register whose index equals port | Port selection unchanged if field bits are unchanged |
| ZeroReg | Read/write R0; disable and inspect | Determine zero-source wiring and persistence of stored contents |
| Branch suppression | Enable IgnoreJMPs around JMP/BRC | No taken transfer; record extension-word handling |
| Indirect memory | LODX/STRX at 0 and 127 | Correct effective address; separately test 128–255 policy |
| GPU state separation | Modify buffer, transfer, clear display/buffer | Determine which targets change and which retain state |

### 11.2 Reproducibility record

A future test record should preserve the Minecraft version, world or schematic revision, active variant, clock setting, configuration bits, program words, initial registers and RAM, and observed state after each step. A useful trace includes PC, instruction word, decoded selectors, ALU inputs, raw ninth bit, raw byte result, written byte, stored flags, and port enables. These signals distinguish a decoding error from an arithmetic or control-timing error.

### 11.3 Engineering interpretation

The design demonstrates deliberate reuse of scarce instruction bits and small hardware interfaces. Register-A reuse reduces immediate-format cost; port-selector reuse separates address selection from transmitted data; configuration bits expose alternate operational modes without multiplying the principal opcode count. Those choices also create verification obligations: an alternate field route must not accidentally enable its ordinary destination, and simultaneous modes require explicit precedence.

The documentation is sufficiently grounded to describe the project's structure and known behavior. A bit-exact assembler, cycle-accurate simulator, or independent hardware reconstruction still requires the missing field layout, reset contract, timing schedule, branch encoding, and mode interactions recorded in Appendix B. The GPU and Network variants remain valuable architectural extensions while retaining their reported unfinished status.

## References

[1] ZeroFlagged. *WWPU Mini: creator clarifications and four GPU construction screenshots*. Direct project documentation supplied for this report, 16 November 2026. Primary source for corrected instruction counts, flags, configuration, I/O routing, variant status, and current GPU command names.

[2] ZeroFlagged. *WWPU Mini ISA — by ZeroFlagged*. Google Sheets project specification, tabs ISA, Flags, CFG, and Hardware. Earlier specification interpreted together with the creator's corrections. https://docs.google.com/spreadsheets/d/18CZHsTv8kb8lvroLcQ0OP1JEus_swREYqa8Py-3VA3A/edit

[3] *WWPU Mini — Documentação completa*. Project documentation dated 6 November 2026. Legacy secondary document supplied with the project; superseded where this report records creator corrections. Retained for historical GPU operand terminology only.

[4] Open Redstone Engineers. *Rules*. Official description of ORE as a Minecraft server and community focused on computational redstone. https://openredstone.org/rules/. Accessed 16 November 2026.

---

## A Construction photographs

All four images were supplied by ZeroFlagged for this report [1]. They are included as project evidence and preserve the visible labels without treating those labels as proof of functional completion. *(As imagens não estão nesta transcrição; só as legendas.)*

- **Figure 2:** First GPU command-label group: DRW, CHR, NMB, MBS, MBC, CSC, CSB, and CCH. The table in Section 8 transcribes and explains these roles.
- **Figure 3:** Second command-label group, including CCB, CNB, PXD, NMD, CEV, and the photographed PNT spelling. The creator's current list uses PND for the final command.
- **Figure 4:** Construction labels for number setting, character-buffer writing, character clearing, and transferring the character buffer to its display. These labels support generalized, target-dependent operand roles.
- **Figure 5:** Construction view showing screen-oriented controls, including drawing and a display buffer. Exact field packing and complete operational behavior remain unspecified.

## B Open details for a bit-exact specification

These questions are localized here so that known behavior remains usable without filling gaps by inference.

- **B1. Instruction fields.** Record opcode position, every operand bit range, bit/byte order, unused-bit rules, and the immediate widths of ADI and SUI.
- **B2. Program control.** Resolve the historical next-word annotation for JMP/BRC, branch-condition selectors, fall-through length, PC overflow, and ignored-branch extension handling.
- **B3. Reset and halt.** Record initial PC, registers, RAM, flags and CFG state; describe HLT exit and instruction behavior at the end of the program.
- **B4. Status wiring.** Define NF, physical flag storage, ninth-bit behavior for subtraction/logical operations, and whether PF/ZF observe pre- or post-saturation data.
- **B5. ZeroReg.** Specify the externally visible result when R0 is selected, the exact read-path behavior, and whether disabled-mode restoration reveals retained contents.
- **B6. Combined modes.** Determine RomMode/RCWCRAM priority, whether a read clears storage, SafeMode/FlagsLock signal selection, and the meaning of one Debug step.
- **B7. I/O contract.** Confirm lane order for the first four bits, invalid port handling, capture edge, and instruction-level cycle counts.
- **B8. GPU command coding.** Supply the fourteen binary codes; settle PND/PNT naming and DRW's exact primitive; define number/character encoding, pixel data, Clear/Push/Move Buffer fields, and CEV's scope.
- **B9. GPU protocol.** Define command strobes, busy/ready behavior, data-return format for PXD/NMD, transfer semantics, timing, and which subcomponents actually function.
- **B10. Network extension.** Supply STRX/LODX opcodes, argument order, address-register selection and out-of-range behavior, and confirm how RAM/ZeroReg modes interact with those instructions.

## C Change record from the earlier documentation

- Separate the Normal, GPU, and Network variants; twenty principal instructions belong to the baseline and two extra memory instructions belong to Network.
- Restore ADD to opcode 00001 and identify opcode 00000 as NOP.
- Define immediate arithmetic as writing back through the register-A selector.
- Replace conventional flag interpretations with the creator's ninth-bit OF and eighth-bit PF definitions.
- Document all seven named configuration modes and retain bit 7 as reserved.
- Correct the GPU output map to ports 2–5 for x1, x0, y1, y0, with instruction on output 6.
- Explain A-selector routing to the port decoder, B-data routing for OUT, and write-selector routing for IN.
- Replace the historical eleven-command GPU list with the current fourteen-command inventory while retaining useful generalized operand terminology.
- Avoid claims of completed graphics integration, a working network, a fixed one-cycle instruction schedule, or measured performance.
