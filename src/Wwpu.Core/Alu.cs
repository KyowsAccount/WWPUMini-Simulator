using System;

namespace Wwpu.Core;

/// <summary>Resultado da ALU: <c>Q</c> bruto de 9 bits (0..511), <c>R = Q &amp; 0xFF</c> e flags.</summary>
public readonly record struct AluResult(int Q, byte R, CpuFlags Flags);

public static class Alu
{
    public static AluResult Compute(Opcode op, byte a, byte b)
    {
        int q = op switch
        {
            Opcode.Add or Opcode.Adi => a + b,
            Opcode.Sub or Opcode.Sui => (a - b) & 0x1FF, // bit 8 = borrow (hipótese B4)
            Opcode.And => a & b,
            Opcode.Or => a | b,
            Opcode.Xor => a ^ b,
            Opcode.Nand => 255 - (a & b),
            Opcode.Nor => 255 - (a | b),
            Opcode.Xnor => 255 - (a ^ b),
            _ => throw new ArgumentException("Opcode não é uma operação ALU.", nameof(op))
        };

        return new AluResult(q, (byte)(q & 0xFF), ComputeFlags(q));
    }

    /// <summary>OF = bit 8 de q; PF = bit 7 de r; ZF = (r == 0); NF via <see cref="ComputeNf"/>.</summary>
    public static CpuFlags ComputeFlags(int q)
    {
        int r = q & 0xFF;
        return new CpuFlags(
            Of: (q & 0x100) != 0,
            Zf: r == 0,
            Pf: (r & 0x80) != 0,
            Nf: ComputeNf(r));
    }

    /// <summary>
    /// Hipótese B4: NF = !PF.
    /// TODO: a definição física de NF não foi estabelecida pelo relatório (Apêndice B4); trocar aqui quando confirmada.
    /// </summary>
    public static bool ComputeNf(int r) => (r & 0x80) == 0;
}
