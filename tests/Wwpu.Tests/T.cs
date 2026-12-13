using System.Linq;
using Wwpu.Core;

namespace Wwpu.Tests;

/// <summary>Atalhos para montar programas de teste sem depender do assembler (M2).</summary>
internal static class T
{
    public static ushort Ldi(int r, int imm) => Isa.EncodeImmediate(Opcode.Ldi, r, imm);
    public static ushort Adi(int r, int imm) => Isa.EncodeImmediate(Opcode.Adi, r, imm);
    public static ushort Sui(int r, int imm) => Isa.EncodeImmediate(Opcode.Sui, r, imm);
    public static ushort Alu(Opcode op, int a, int b, int d) => Isa.EncodeAlu(op, a, b, d);
    public static ushort Add(int a, int b, int d) => Alu(Opcode.Add, a, b, d);
    public static ushort Sub(int a, int b, int d) => Alu(Opcode.Sub, a, b, d);
    public static ushort Str(int r, int addr) => Isa.EncodeMemory(Opcode.Str, r, addr);
    public static ushort Lod(int r, int addr) => Isa.EncodeMemory(Opcode.Lod, r, addr);
    public static ushort In(int port, int d) => Isa.EncodeIn(port, d);
    public static ushort Out(int port, int b) => Isa.EncodeOut(port, b);
    public static ushort Mov(int a, int d) => Isa.EncodeMov(a, d);
    public static ushort Jmp(int target) => Isa.EncodeJmp(target);
    public static ushort Brc(BrcCondition c, int target) => Isa.EncodeBrc((int)c, target);
    /// <summary>CFG com os modos listados ligados e todos os outros desligados (sem argumentos: desliga tudo).</summary>
    public static ushort Cfg(params CfgMode[] modes) => Isa.EncodeCfg(CfgBits.Mask(modes));
    public static ushort Hlt() => Isa.EncodeSimple(Opcode.Hlt);
    public static ushort Nop() => Isa.EncodeSimple(Opcode.Nop);

    public static WwpuCpu Cpu(SimulatorOptions? options, params ushort[] program)
    {
        WwpuCpu cpu = new WwpuCpu(options);
        cpu.LoadProgram(program.ToList());
        return cpu;
    }

    public static WwpuCpu Cpu(params ushort[] program) => Cpu(null, program);

    public static WwpuCpu RunToHalt(WwpuCpu cpu, int maxSteps = 2000)
    {
        for (int i = 0; i < maxSteps && !cpu.Halted; i++)
        {
            cpu.Step();
        }

        return cpu;
    }

    /// <summary>Roda "LDI R1,a; LDI R2,b; ADD R1,R2,R3; HLT".</summary>
    public static WwpuCpu RunAdd(int a, int b, SimulatorOptions? options = null)
    {
        return RunToHalt(Cpu(options, Ldi(1, a), Ldi(2, b), Add(1, 2, 3), Hlt()));
    }
}
