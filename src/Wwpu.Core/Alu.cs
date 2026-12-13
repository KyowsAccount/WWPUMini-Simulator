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
            Opcode.Sub or Opcode.Sui => 0x100 | ((a - b) & 0xFF), // 9º bit sempre ligado (autor, 12/12/2026)
            Opcode.And => a & b,
            Opcode.Or => a | b,
            Opcode.Xor => a ^ b,
            Opcode.Nand => 0x100 | (255 - (a & b)), // inversores também invertem o 9º bit: sempre ligado
            Opcode.Nor => 0x100 | (255 - (a | b)),
            Opcode.Xnor => 0x100 | (255 - (a ^ b)),
            _ => throw new ArgumentException("Opcode não é uma operação ALU.", nameof(op))
        };

        return new AluResult(q, (byte)(q & 0xFF), ComputeFlags(q));
    }

    /// <summary>OF = bit 8 de q; PF = bit 7 de r; ZF = (r == 0); NF = PF AND NOT OF (MSB e não carry out).</summary>
    public static CpuFlags ComputeFlags(int q)
    {
        int r = q & 0xFF;
        bool of = (q & 0x100) != 0;
        bool pf = (r & 0x80) != 0;
        return new CpuFlags(Of: of, Zf: r == 0, Pf: pf, Nf: pf && !of);
    }
}
