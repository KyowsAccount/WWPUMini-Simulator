using System;
using System.Collections.Generic;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// Testes exaustivos contra modelos de referência escritos só a partir da SPEC (não do código):
/// a ALU em todos os pares de bytes, a CPU inteira em todas as 65.536 palavras e o desmontador/montador.
/// </summary>
public sealed class ExhaustiveWordTests
{
    // ---------- ALU: 10 operações × 65.536 pares, contra um somador bit a bit ----------

    private static (int R, bool Of) RippleAdd(byte a, byte b, int carryIn)
    {
        int carry = carryIn;
        int r = 0;
        for (int i = 0; i < 8; i++)
        {
            int ai = (a >> i) & 1;
            int bi = (b >> i) & 1;
            r |= (ai ^ bi ^ carry) << i;
            carry = (ai & bi) | (carry & (ai ^ bi));
        }

        return (r, carry == 1);
    }

    /// <summary>SPEC §3: OF = 9º bit; ADD/ADI guardam o carry real; SUB/SUI/NAND/NOR/XNOR têm o 9º bit sempre ligado.</summary>
    private static (int R, bool Of) AluModel(Opcode op, byte a, byte b)
    {
        int bitwise(Func<int, int, int> f)
        {
            int r = 0;
            for (int i = 0; i < 8; i++)
            {
                r |= f((a >> i) & 1, (b >> i) & 1) << i;
            }

            return r;
        }

        switch (op)
        {
            case Opcode.Add:
            case Opcode.Adi:
                return RippleAdd(a, b, 0);
            case Opcode.Sub:
            case Opcode.Sui:
                return (RippleAdd(a, (byte)(~b & 0xFF), 1).R, true); // a - b = a + ~b + 1, mas o 9º bit é sempre 1
            case Opcode.And:
                return (bitwise((x, y) => x & y), false);
            case Opcode.Or:
                return (bitwise((x, y) => x | y), false);
            case Opcode.Xor:
                return (bitwise((x, y) => x ^ y), false);
            case Opcode.Nand:
                return (bitwise((x, y) => 1 - (x & y)), true);
            case Opcode.Nor:
                return (bitwise((x, y) => 1 - (x | y)), true);
            case Opcode.Xnor:
                return (bitwise((x, y) => 1 - (x ^ y)), true);
            default:
                throw new ArgumentOutOfRangeException(nameof(op));
        }
    }

    public static IEnumerable<object[]> AluOps() =>
        new[] { Opcode.Add, Opcode.Adi, Opcode.Sub, Opcode.Sui, Opcode.And, Opcode.Or, Opcode.Xor, Opcode.Nand, Opcode.Nor, Opcode.Xnor }
            .Select(op => new object[] { op });

    [Theory]
    [MemberData(nameof(AluOps))]
    public void Alu_MatchesTheBitByBitModel_ForAll65536BytePairs(Opcode op)
    {
        int wrong = 0;
        string first = "";
        for (int a = 0; a < 256; a++)
        {
            for (int b = 0; b < 256; b++)
            {
                (int r, bool of) = AluModel(op, (byte)a, (byte)b);
                AluResult got = Alu.Compute(op, (byte)a, (byte)b);
                bool pf = (r & 0x80) != 0;
                bool ok = got.R == r && got.Q == (r | (of ? 0x100 : 0))
                    && got.Flags == new CpuFlags(Of: of, Zf: r == 0, Pf: pf, Nf: pf && !of);
                if (!ok && wrong++ == 0)
                {
                    first = $"{op} {a},{b}: esperado r={r} OF={of}; obtido q={got.Q} {got.Flags}";
                }
            }
        }

        Assert.True(wrong == 0, $"{wrong} divergências; primeira: {first}");
    }

    // ---------- CPU: uma palavra qualquer (65.536) em cada variante e vários CFG ----------

    private sealed class Model
    {
        public int Pc;
        public readonly byte[] R = new byte[8];
        public readonly byte[] Ram = new byte[128];
        public readonly byte[] In = new byte[6];
        public readonly byte[] Out = new byte[7];
        public bool Of, Zf, Pf, Nf, Halted;
        public byte Cfg;
        public byte Pg, Rb; // PAGE e BANK (sem efeito visível com 256 palavras e 128 bytes, mas têm de ser guardados)
        public CpuVariant Variant;
        public IndirectAddressMode Indirect;

        private bool Mode(int bit) => (Cfg & (1 << bit)) != 0;

        private byte Read(int i) => i == 0 && Mode(0) ? (byte)0 : R[i]; // ZeroReg

        private void Write(int i, byte v)
        {
            bool zeroReg = Mode(0);
            if (i == 0 && zeroReg)
            {
                return;
            }

            R[i] = v;
            if (!zeroReg)
            {
                R[0] = v; // sem ZeroReg, R0 captura todo resultado escrito no banco
            }
        }

        private void RamWrite(int addr, byte v)
        {
            if (Mode(3))
            {
                return; // RomMode vence RCWCRAM
            }

            Ram[addr] = Mode(5) ? (byte)0 : v;
        }

        private byte RamRead(int addr) => Mode(5) ? (byte)0 : Ram[addr];

        // Padrão do hardware: último byte de OUT 6; modo alternativo: conteúdo de Rb. Sempre & 0x7F (a RAM tem 128 bytes).
        private int IndirectAddress(int b) => (Indirect == IndirectAddressMode.Port6 ? Out[6] : Read(b)) & 0x7F;

        private void Alu(Opcode op, byte a, byte b, int dest)
        {
            (int r, bool of) = AluModel(op, a, b);
            bool saturate = Mode(6) && of && (op == Opcode.Add || op == Opcode.Adi); // SafeMode: só o carry real de ADD/ADI
            if (!Mode(1)) // FlagsLock
            {
                Of = of;
                Zf = r == 0;
                Pf = (r & 0x80) != 0;
                Nf = Pf && !Of;
            }

            Write(dest, saturate ? (byte)255 : (byte)r);
        }

        private bool Condition(int selector) => selector switch
        {
            1 => Pf,
            2 => Nf,
            3 => Zf,
            4 => !Zf,
            5 => !Of,
            6 => Of,
            _ => false // 0 e 7 nunca desviam
        };

        public void Step(ushort w)
        {
            int op = w & 0x1F;
            int a = (w >> 5) & 7;
            int b = (w >> 8) & 7;
            int d = (w >> 11) & 7;
            byte imm = (byte)(w >> 8);
            int addr7 = (w >> 8) & 0x7F;
            int next = (Pc + 1) & 0xFF;
            bool network = Variant == CpuVariant.Network;

            switch ((Opcode)op)
            {
                case Opcode.Nop:
                    break;
                case Opcode.Add: case Opcode.Sub: case Opcode.And: case Opcode.Or: case Opcode.Xor:
                case Opcode.Nand: case Opcode.Nor: case Opcode.Xnor:
                    Alu((Opcode)op, Read(a), Read(b), d);
                    break;
                case Opcode.Adi: case Opcode.Sui:
                    Alu((Opcode)op, Read(a), imm, a);
                    break;
                case Opcode.Ldi:
                    Write(a, imm);
                    break;
                case Opcode.Str:
                    RamWrite(addr7, Read(a));
                    break;
                case Opcode.Lod:
                    Write(a, RamRead(addr7));
                    break;
                case Opcode.In:
                    Write(d, a is >= 1 and <= 5 ? In[a] : (byte)0);
                    break;
                case Opcode.Out:
                {
                    byte v = Read(b);
                    if (a is >= 1 and <= 6)
                    {
                        Out[a] = v;
                        if (a == 1 && v == 255 && network)
                        {
                            In[1] = 0;
                            In[2] = 0; // 255 em OUT 1 limpa IN 1 e IN 2 (rede)
                        }
                    }

                    break;
                }
                case Opcode.Mov:
                    Write(d, Read(a));
                    break;
                case Opcode.Jmp:
                    if (!Mode(4))
                    {
                        next = imm;
                    }

                    break;
                case Opcode.Brc:
                    if (!Mode(4) && Condition(a))
                    {
                        next = imm;
                    }

                    break;
                case Opcode.Cfg:
                    Cfg = imm;
                    break;
                case Opcode.Page:
                    Pg = imm;
                    break;
                case Opcode.Bank:
                    Rb = imm;
                    break;
                case Opcode.Hlt:
                    Halted = true;
                    next = Pc;
                    break;
                case Opcode.Strx when network:
                    RamWrite(IndirectAddress(b), Read(a));
                    break;
                case Opcode.Lodx when network:
                    Write(a, RamRead(IndirectAddress(b)));
                    break;
                default:
                    break; // STRX/LODX fora da Network e opcodes 23..31: NOP
            }

            Pc = next;
        }
    }

    private static readonly byte[] CfgValues = { 0x00, 0x01, 0x02, 0x08, 0x10, 0x20, 0x40, 0x41, 0x28, 0x68, 0x7F, 0xFF };

    private static readonly Opcode[] SeedOps = { Opcode.Add, Opcode.Sub, Opcode.And, Opcode.Or, Opcode.Xor, Opcode.Nand, Opcode.Nor, Opcode.Xnor };

    /// <summary>
    /// Uma ALU antes da palavra de teste dá flags variados ao BRC e a quem deve preservá-los; na Network,
    /// OUT 6, R7 dá um endereço indireto não nulo a STRX/LODX.
    /// </summary>
    private static ushort[] Program(CpuVariant variant, ushort word, Random rng)
    {
        ushort seed = Isa.EncodeAlu(SeedOps[rng.Next(SeedOps.Length)], rng.Next(8), rng.Next(8), rng.Next(1, 8));
        return variant == CpuVariant.Network ? new[] { seed, Isa.EncodeOut(6, 7), word } : new[] { seed, word };
    }

    private static string? Compare(Model m, WwpuCpu cpu, int steps)
    {
        CpuSnapshot s = cpu.Snapshot();
        if (s.Pc != m.Pc) return $"PC {s.Pc} != {m.Pc}";
        if (s.Halted != m.Halted) return $"Halted {s.Halted} != {m.Halted}";
        if (s.Cfg != m.Cfg) return $"CFG {s.Cfg} != {m.Cfg}";
        if (s.Page != m.Pg || s.Bank != m.Rb) return $"PAGE/BANK {s.Page}/{s.Bank} != {m.Pg}/{m.Rb}";
        if (s.Flags != new CpuFlags(m.Of, m.Zf, m.Pf, m.Nf)) return $"flags {s.Flags} != OF={m.Of} ZF={m.Zf} PF={m.Pf} NF={m.Nf}";
        for (int i = 0; i < 8; i++)
        {
            if (s.Registers[i] != m.R[i]) return $"R{i} {s.Registers[i]} != {m.R[i]}";
        }

        for (int i = 0; i < 128; i++)
        {
            if (s.Ram[i] != m.Ram[i]) return $"RAM[{i}] {s.Ram[i]} != {m.Ram[i]}";
        }

        for (int i = 1; i <= 5; i++)
        {
            if (s.Inputs[i] != m.In[i]) return $"IN{i} {s.Inputs[i]} != {m.In[i]}";
        }

        for (int i = 1; i <= 6; i++)
        {
            if (s.Outputs[i] != m.Out[i]) return $"OUT{i} {s.Outputs[i]} != {m.Out[i]}";
        }

        return s.Cycles == steps ? null : $"ciclos {s.Cycles} != {steps}";
    }

    [Theory]
    [InlineData(CpuVariant.Normal, IndirectAddressMode.Port6)]
    [InlineData(CpuVariant.Network, IndirectAddressMode.Port6)]
    [InlineData(CpuVariant.Network, IndirectAddressMode.Register)]
    [InlineData(CpuVariant.Gpu, IndirectAddressMode.Port6)]
    public void EveryWord_ExecutesLikeTheSpecModel_InEveryVariantAndCfg(CpuVariant variant, IndirectAddressMode indirect)
    {
        WwpuCpu cpu = new WwpuCpu(new SimulatorOptions { Variant = variant, IndirectMode = indirect });
        List<string> divergences = new List<string>();
        Random rng = new Random(12345);

        foreach (byte cfg in CfgValues)
        {
            for (int word = 0; word <= ushort.MaxValue; word++)
            {
                ushort w = (ushort)word;
                // GPU: OUT 6 aciona a GPU (testada à parte); fora isso a CPU se comporta como a Normal.
                if (variant == CpuVariant.Gpu && (w & 0x1F) == (int)Opcode.Out && ((w >> 5) & 7) == 6)
                {
                    continue;
                }

                Model m = new Model { Variant = variant, Indirect = indirect };
                cpu.Reset();
                ushort[] program = Program(variant, w, rng);
                cpu.LoadProgram(program);
                for (int i = 0; i < 8; i++)
                {
                    byte v = i == 0 ? (byte)0x5A : (byte)rng.Next(256);
                    cpu.SetRegister(i, v);
                    m.R[i] = v;
                }

                for (int i = 0; i < 128; i++)
                {
                    byte v = (byte)rng.Next(256);
                    cpu.WriteRam(i, v);
                    m.Ram[i] = v;
                }

                for (int p = 1; p <= 5; p++)
                {
                    byte v = (byte)rng.Next(256);
                    cpu.SetInput(p, v);
                    m.In[p] = v;
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    cpu.SetCfg((CfgMode)bit, (cfg & (1 << bit)) != 0);
                }

                m.Cfg = cfg;
                for (int i = 0; i < program.Length; i++)
                {
                    cpu.Step();
                    m.Step(program[i]);
                }

                string? diff = Compare(m, cpu, program.Length);
                if (diff is not null && divergences.Count < 5)
                {
                    divergences.Add($"{variant}/{indirect} CFG=0x{cfg:X2} palavra=0x{w:X4} ({Disassembler.Disassemble(w)}): {diff}");
                }
                else if (diff is not null)
                {
                    divergences.Add("");
                }
            }
        }

        Assert.True(divergences.Count == 0, $"{divergences.Count} divergências; primeiras:\n" + string.Join("\n", divergences.Where(x => x.Length > 0)));
    }

    // ---------- Desmontador e montador: toda palavra canônica volta como a mesma palavra ----------

    private static ushort UsedMask(InstructionFormat format)
    {
        int mask = 0;
        foreach (FieldSpan span in Isa.FieldSpans(format).Where(s => s.Kind != FieldKind.Unused))
        {
            for (int bit = span.Lo; bit <= span.Hi; bit++)
            {
                mask |= 1 << bit;
            }
        }

        return (ushort)mask;
    }

    private static bool IsOutOfRangeSelector(DecodedInstruction d) => d.Opcode switch
    {
        Opcode.In => d.Port is 0 or > 5,
        Opcode.Out => d.Port is 0 or > 6,
        Opcode.Brc => d.Cond is 0 or 7,
        _ => false
    };

    [Fact]
    public void EveryDefinedWord_DisassemblesAndReassemblesToItsCanonicalForm()
    {
        List<string> problems = new List<string>();
        int total = 0;
        int rejectedOnPurpose = 0;
        for (int word = 0; word <= ushort.MaxValue; word++)
        {
            ushort w = (ushort)word;
            DecodedInstruction d = Isa.Decode(w);
            string text = Disassembler.Disassemble(w); // não pode lançar exceção em nenhuma palavra
            if (!d.IsDefined)
            {
                continue;
            }

            // O montador recusa de propósito porta de IN fora de 1..5, de OUT fora de 1..6 e condição de BRC fora de 1..6;
            // a CPU tolera essas palavras (lê 0, ignora a escrita, nunca desvia). Conferido pelo teste seguinte.
            if (IsOutOfRangeSelector(d))
            {
                rejectedOnPurpose++;
                Assert.False(Assembler.Assemble(text, CpuVariant.Network).Success, $"'{text}' deveria ser recusada");
                continue;
            }

            total++;
            ushort canonical = (ushort)(w & UsedMask(d.Format));
            AssemblyResult result = Assembler.Assemble(text, CpuVariant.Network, ramSize: 256); // endereço direto de 8 bits (o bit 15 vale)
            if (!result.Success || result.Words.Length != 1 || result.Words[0] != canonical)
            {
                if (problems.Count < 8)
                {
                    string got = result.Success ? string.Join(",", result.Words.Select(x => $"0x{x:X4}")) : result.Errors.FirstOrDefault()?.Message ?? "erro";
                    problems.Add($"0x{w:X4} '{text}' → esperado 0x{canonical:X4}, obtido {got}");
                }
                else
                {
                    problems.Add("");
                }
            }
        }

        Assert.Equal(768 + 512 + 512, rejectedOnPurpose); // IN: portas 0, 6, 7; OUT: 0 e 7; BRC: 0 e 7 (2.048 palavras por opcode)
        Assert.True(total > 0);
        Assert.True(problems.Count == 0, $"{problems.Count} palavras não voltam; primeiras:\n" + string.Join("\n", problems.Where(x => x.Length > 0)));
    }
}
