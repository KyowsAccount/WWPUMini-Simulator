using System.Linq;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

public sealed class CompilerErrorTests
{
    private static AssemblyDiagnostic FirstError(string source, SourceLanguage language, CpuVariant variant = CpuVariant.Normal)
    {
        CompileResult r = Compile(source, language, variant);
        Assert.False(r.Success, "devia falhar:\n" + source);
        return r.Errors.First();
    }

    [Fact]
    public void UndefinedVariable_ReportsLineColumnAndSuggestion()
    {
        AssemblyDiagnostic e = FirstError("void main() {\n    u8 total = 0;\n    totl = 5;\n}\n", SourceLanguage.C);
        Assert.Equal(3, e.Line);
        Assert.Equal(5, e.Column);
        Assert.Contains("'totl'", e.Message);
        Assert.Contains("Quis dizer 'total'?", e.Message);
    }

    [Fact]
    public void MissingSemicolon_PointsAtTheNextToken()
    {
        AssemblyDiagnostic e = FirstError("void main() {\n    u8 a = 1\n    a = 2;\n}\n", SourceLanguage.C);
        Assert.Equal(3, e.Line);
        Assert.Contains("Esperava ';'", e.Message);
    }

    [Fact]
    public void MissingMain_IsReported()
    {
        AssemblyDiagnostic e = FirstError("u8 x = 1;\n", SourceLanguage.C);
        Assert.Contains("main()", e.Message);
    }

    [Fact]
    public void Recursion_IsRejectedWithAnExplanation()
    {
        AssemblyDiagnostic e = FirstError("""
            u8 fat(u8 n) { if (n < 2) return 1; return n * fat(n - 1); }
            void main() { out(1, fat(5)); }
            """, SourceLanguage.C);
        Assert.Contains("recursão", e.Message);
        Assert.Contains("pilha", e.Message);
    }

    [Fact]
    public void Ports_MustBeConstantAndInRange()
    {
        Assert.Contains("constante", FirstError("void main() { u8 p = inp(1); out(p, 1); }", SourceLanguage.C).Message);
        Assert.Contains("1 a 6", FirstError("void main() { out(9, 1); }", SourceLanguage.C).Message);
        Assert.Contains("1 a 5", FirstError("void main() { u8 a = inp(6); }", SourceLanguage.C).Message);
    }

    [Fact]
    public void Ram_Overflow_IsReported()
    {
        AssemblyDiagnostic e = FirstError("u8 a[100]; u8 b[100]; void main() { a[0] = 1; b[0] = 2; }", SourceLanguage.C);
        Assert.Contains("128 bytes", e.Message);
    }

    [Fact]
    public void ConstantIndexOutOfRange_IsReported()
    {
        AssemblyDiagnostic e = FirstError("u8 v[3]; void main() { v[3] = 1; }", SourceLanguage.C);
        Assert.Contains("fora do vetor 'v'", e.Message);
    }

    [Fact]
    public void ConstantsCannotBeAssigned()
    {
        Assert.Contains("constante", FirstError("#define N 3\nvoid main() { N = 4; }", SourceLanguage.C).Message);
        Assert.Contains("constante", FirstError("const u8 k = 3;\nvoid main() { k++; }", SourceLanguage.C).Message);
    }

    [Fact]
    public void WrongArgumentCount_AndVoidInExpression()
    {
        Assert.Contains("espera 2 argumento", FirstError("u8 f(u8 a, u8 b) { return a; } void main() { out(1, f(1)); }", SourceLanguage.C).Message);
        Assert.Contains("não devolve valor", FirstError("void g() { } void main() { u8 x = g(); }", SourceLanguage.C).Message);
    }

    [Fact]
    public void BreakOutsideLoop_ConstantDivisionByZero_AndVariableShift()
    {
        Assert.Contains("fora de um laço", FirstError("void main() { break; }", SourceLanguage.C).Message);
        Assert.Contains("Divisão por zero", FirstError("void main() { u8 a = inp(1); out(1, a / 0); }", SourceLanguage.C).Message);
        Assert.Contains("quantidade constante", FirstError("void main() { u8 a = inp(1); u8 n = inp(2); out(1, a << n); }", SourceLanguage.C).Message);
    }

    [Fact]
    public void LiteralOutOfRange_IsRejected()
    {
        AssemblyDiagnostic e = FirstError("void main() { u8 a = 300; }", SourceLanguage.C);
        Assert.Contains("300", e.Message);
        Assert.Contains("8 bits", e.Message);
    }

    [Fact]
    public void UnsupportedTypes_AndPointers_AreExplained()
    {
        Assert.Contains("8 bits", FirstError("long x; void main() { }", SourceLanguage.C).Message);
        Assert.Contains("Ponteiros", FirstError("u8 *p; void main() { }", SourceLanguage.C).Message);
    }

    [Fact]
    public void WideInt_CompilesWithAWarning()
    {
        CompileResult r = Compile("void main() { int a = 200; out(1, a); }", SourceLanguage.C);
        Assert.True(r.Success);
        Assert.Contains(r.Warnings, w => w.Message.Contains("8 bits"));
    }

    [Fact]
    public void Python_Errors_AreHelpful()
    {
        Assert.Contains("out(porta, valor)", FirstError("print(3)\n", SourceLanguage.Python).Message);
        Assert.Contains("//", FirstError("x = 4 / 2\n", SourceLanguage.Python).Message);
        Assert.Contains("import", FirstError("import math\n", SourceLanguage.Python).Message);
        Assert.Contains("range", FirstError("for x in [1, 2]:\n    pass\n", SourceLanguage.Python).Message);
        AssemblyDiagnostic indent = FirstError("if 1:\n        x = 1\n    y = 2\n", SourceLanguage.Python);
        Assert.Equal(3, indent.Line);
        Assert.Contains("Recuo", indent.Message);
    }

    [Fact]
    public void TooManyInstructions_IsCaughtByTheAssembler_WithAMappableLine()
    {
        string body = string.Concat(Enumerable.Repeat("    out(1, a);\n", 65600));
        string src = "void main() {\n    u8 a = inp(1);\n" + body + "}\n";
        CompileResult r = Compile(src, SourceLanguage.C);
        Assert.True(r.Success);
        AssemblyResult asm = Assembler.Assemble(r.Assembly, CpuVariant.Normal);
        Assert.False(asm.Success);
        AssemblyDiagnostic error = asm.Errors.First();
        Assert.Contains("65.536", error.Message);
        Assert.InRange(error.Line, 1, r.AsmLineToSourceLine.Length);
        Assert.True(r.AsmLineToSourceLine[error.Line - 1] >= 3, "a linha do erro precisa apontar para o código-fonte");
    }

    [Fact]
    public void RangeWithBigStep_DoesNotWrapAround()
    {
        Assert.Equal(new[] { 0, 100, 200 }, Run("for i in range(0, 255, 100):\n    out(1, i)\n", SourceLanguage.Python).Out1);
        Assert.Equal(new[] { 250, 150, 50 }, Run("for i in range(250, 0, -100):\n    out(1, i)\n", SourceLanguage.Python).Out1);
        Assert.Equal(new[] { 0, 3, 6 }, Run("for i in range(0, 8, 3):\n    out(1, i)\n", SourceLanguage.Python).Out1);
    }
}
