namespace Wwpu.Core;

/// <summary>Papéis dos registradores na última instrução executada (marcas [Ra][Rb][Rd] do inspetor).</summary>
public static class RegisterRoles
{
    public static (int? Ra, int? Rb, int? Rd) Of(StepTrace? last)
    {
        // Sem leitura nem escrita registrada (NOP, STRX/LODX fora da Network, opcode indefinido): nada foi usado.
        if (last is null || !last.Executed || (last.RegisterReads.IsEmpty && last.RegisterWrite is null))
        {
            return (null, null, null);
        }

        DecodedInstruction d = last.Decoded;
        return d.Format switch
        {
            InstructionFormat.Alu3 => (d.A, d.B, d.D),
            InstructionFormat.RegImm => d.Opcode == Opcode.Ldi ? (null, null, d.A) : (d.A, null, d.A),
            InstructionFormat.RamDirect => d.Opcode == Opcode.Str ? (d.A, null, null) : (null, null, d.A),
            InstructionFormat.In => (null, null, d.D),
            InstructionFormat.Out => (null, d.B, null),
            InstructionFormat.Mov => (d.A, null, d.D),
            InstructionFormat.Indirect => d.Opcode == Opcode.Strx
                ? (d.A, last.RegisterReads.Length > 1 ? d.B : null, null)
                : (null, last.RegisterReads.Length > 0 ? d.B : null, d.A),
            _ => (null, null, null)
        };
    }
}
