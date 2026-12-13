using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>
/// Valida a técnica de comparação "a &lt; b" para bytes sem sinal de 0 a 255 que docs/COMPILADOR.md propõe.
/// Como o 9º bit do SUB é sempre 1, não existe "borrow": a técnica usa o bit 7 (PF) em duas etapas.
/// </summary>
public sealed class ComparisonTechniqueTests
{
    // R1 = a, R2 = b  ->  R7 = 1 se a < b, senão 0. R0 fica em zero com ZeroReg.
    private const string UnsignedLessThan = """
            CFG ZeroReg, 1
            XOR R1, R2, R3       ; PF = bit 7 de a ^ b: os bits mais altos são diferentes?
            BRC PF, difere
            SUB R1, R2, R3       ; mesmo bit 7: |a - b| < 128, então PF = 1 só quando a < b
            BRC PF, menor
            JMP nao_menor
        difere:
            ADD R1, R0, R3       ; copia a e deixa PF = bit 7 de a
            BRC PF, nao_menor    ; a >= 128 e b < 128: a > b
        menor:                   ; a < 128 e b >= 128: a < b
            LDI R7, 1
            HLT
        nao_menor:
            LDI R7, 0
            HLT
        """;

    [Fact]
    public void UnsignedLessThan_IsCorrectForAll65536Bytepairs()
    {
        AssemblyResult res = Assembler.Assemble(UnsignedLessThan);
        Assert.True(res.Success, string.Join("; ", res.Errors.Select(e => e.Message)));

        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(res.Words);
        for (int a = 0; a < 256; a++)
        {
            for (int b = 0; b < 256; b++)
            {
                cpu.Reset();
                cpu.SetRegister(1, (byte)a);
                cpu.SetRegister(2, (byte)b);
                T.RunToHalt(cpu, maxSteps: 20);

                Assert.True(cpu.Halted, $"{a} < {b}: não terminou");
                Assert.Equal(a < b ? 1 : 0, cpu.GetRegister(7));
            }
        }
    }
}
