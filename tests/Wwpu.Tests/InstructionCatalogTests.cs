using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>A referência mostrada na interface sai do catálogo; estes testes a amarram ao montador e ao ISA.</summary>
public sealed class InstructionCatalogTests
{
    private static CpuVariant VariantFor(InstructionInfo info) => info.OnlyIn ?? CpuVariant.Normal;

    [Fact]
    public void Catalog_CoversEveryDefinedOpcodeExactlyOnce_InOpcodeOrder()
    {
        Assert.Equal(
            Enumerable.Range(0, Isa.MaxDefinedOpcode + 1).Select(i => (Opcode)i),
            InstructionCatalog.All.Select(i => i.Opcode));
    }

    [Fact]
    public void EveryExample_Assembles_ToItsOwnOpcode()
    {
        foreach (InstructionInfo info in InstructionCatalog.All)
        {
            AssemblyResult res = Assembler.Assemble(info.Example, VariantFor(info));
            Assert.True(res.Success, $"{info.Mnemonic}: {string.Join("; ", res.Errors.Select(e => e.Message))}");
            Assert.Single(res.Words);
            Assert.Equal(info.Opcode, Isa.Decode(res.Words[0]).Opcode);
        }
    }

    [Fact]
    public void EverySyntax_StartsWithTheMnemonic_AndHasTheSameOperandCountAsTheExample()
    {
        static int Operands(string text)
        {
            string rest = text.Contains(' ') ? text[(text.IndexOf(' ') + 1)..] : string.Empty;
            return rest.Length == 0 ? 0 : rest.Split(',').Length;
        }

        foreach (InstructionInfo info in InstructionCatalog.All)
        {
            Assert.StartsWith(info.Mnemonic, info.Syntax);
            Assert.StartsWith(info.Mnemonic, info.Example);
            Assert.Equal(Operands(info.Syntax), Operands(info.Example));
            Assert.False(string.IsNullOrWhiteSpace(info.Summary));
        }
    }

    [Fact]
    public void UpdatesFlags_IsTrueExactlyForTheTenAluInstructions()
    {
        Assert.Equal(
            Enumerable.Range(1, 10).Select(i => (Opcode)i),
            InstructionCatalog.All.Where(i => i.UpdatesFlags).Select(i => i.Opcode));
    }

    [Fact]
    public void StrxAndLodx_AreMarkedAsNetworkOnly_TheRestAreNot()
    {
        Assert.Equal(
            new[] { Opcode.Strx, Opcode.Lodx },
            InstructionCatalog.All.Where(i => i.OnlyIn == CpuVariant.Network).Select(i => i.Opcode));
    }

    [Fact]
    public void BrcFlags_MatchTheCodesTheAssemblerProduces_IncludingAliases()
    {
        Assert.Equal(6, InstructionCatalog.Flags.Count);
        foreach (FlagInfo flag in InstructionCatalog.Flags)
        {
            foreach (string name in new[] { flag.Name, flag.Alias, flag.Code.ToString() }.Where(n => n.Length > 0))
            {
                AssemblyResult res = Assembler.Assemble($"BRC {name}, 0");
                Assert.True(res.Success, name);
                Assert.Equal(flag.Code, Isa.Decode(res.Words[0]).Cond);
            }
        }
    }

    [Fact]
    public void CfgModes_MatchTheBitsTheAssemblerProduces()
    {
        Assert.Equal(Enumerable.Range(0, 8), InstructionCatalog.Modes.Select(m => m.Bit));
        foreach (ModeInfo mode in InstructionCatalog.Modes)
        {
            AssemblyResult res = Assembler.Assemble($"CFG {mode.Name}");
            Assert.True(res.Success, mode.Name);
            Assert.Equal(1 << mode.Bit, Isa.Decode(res.Words[0]).Imm8);
            Assert.False(string.IsNullOrWhiteSpace(mode.Effect));
        }
    }

    [Fact]
    public void CompleteExample_AssemblesRunsToHalt_AndCountsToFiveOnPortOne()
    {
        AssemblyResult res = Assembler.Assemble(InstructionCatalog.CompleteExample);
        Assert.True(res.Success, string.Join("; ", res.Errors.Select(e => e.Message)));

        WwpuCpu cpu = new WwpuCpu();
        cpu.LoadProgram(res.Words);
        T.RunToHalt(cpu);

        Assert.True(cpu.Halted);
        Assert.Equal(5, cpu.GetOutput(1));
        Assert.Equal(5, cpu.GetRegister(1));
    }

    [Fact]
    public void WritingRules_AreNotEmpty()
    {
        Assert.True(InstructionCatalog.WritingRules.Count >= 8);
        Assert.All(InstructionCatalog.WritingRules, r => Assert.False(string.IsNullOrWhiteSpace(r.Text)));
    }

    [Theory]
    [InlineData("", 23)]
    [InlineData("add", 1)]
    [InlineData("ADI", 1)]
    [InlineData("  rede  ", 2)]      // STRX e LODX falam de rede
    [InlineData("memória", 4)]       // STR, LOD, STRX e LODX falam de memória
    public void Search_MatchesMnemonicGroupOrSummary_IgnoringCaseAndSpaces(string query, int atLeast)
    {
        Assert.True(InstructionCatalog.Search(query).Count() >= atLeast);
    }

    [Fact]
    public void Search_WithNoMatch_ReturnsNothing()
    {
        Assert.Empty(InstructionCatalog.Search("xyzzy-nada"));
    }
}
