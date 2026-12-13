using System.Collections.Generic;
using Wwpu.Compiler;
using Wwpu.Core;
using Xunit;
using static Wwpu.Tests.CompilerHarness;

namespace Wwpu.Tests;

/// <summary>Casos de borda do compilador que costumam quebrar: aninhamentos, vetores com índices complicados, variantes.</summary>
public sealed class CompilerEdgeTests
{
    [Fact]
    public void NestedCalls_AndTheSameFunctionTwiceInOneExpression()
    {
        Outcome o = Run("""
            u8 dobro(u8 x) { return x + x; }
            u8 soma3(u8 a, u8 b, u8 c) { return a + b + c; }
            void main() {
                u8 n = inp(1);
                out(1, dobro(dobro(dobro(n))));
                out(1, dobro(n) + dobro(n + 1));
                out(1, soma3(dobro(1), dobro(2), soma3(1, 2, 3)));
                u8 r = dobro(n);
                r = dobro(r);
                out(1, r);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 3 });
        Assert.Equal(new[] { 24, 14, 12, 12 }, o.Out1);
    }

    [Fact]
    public void FunctionCall_CanModifyAGlobalReadBesideIt()
    {
        // à esquerda do + o valor é lido ANTES da chamada (como em Python); a chamada muda g depois
        Outcome o = Run("""
            u8 g = 5;
            u8 mexe() { g = g + 10; return 1; }
            void main() {
                out(1, g + mexe());
                out(1, g);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 6, 15 }, o.Out1);
    }

    [Fact]
    public void ArrayElementCompoundAssign_AndIndexedIndex()
    {
        string src = """
            u8 v[5] = {4, 0, 2, 1, 3};
            void main() {
                u8 i;
                for (i = 0; i < 5; i++) {
                    v[i] += 10;
                }
                out(1, v[v[1] - 10]);   // v[0] = 14
                out(1, v[v[3] - 10]);   // v[1] = 10
                v[v[0] - 12] = 99;      // v[2] = 99
                out(1, v[2]);
            }
            """;
        Assert.Equal(new[] { 14, 10, 99 }, Run(src, SourceLanguage.C).Out1);
        Assert.Equal(new[] { 14, 10, 99 }, Run(src, SourceLanguage.C, CpuVariant.Network).Out1);
    }

    [Fact]
    public void Python_ListsModifiedInsideFunctions_NeedNoGlobal()
    {
        Outcome o = Run("""
            dados = [0, 0, 0]

            def marca(i, valor):
                dados[i] = valor

            marca(1, 7)
            marca(2, 9)
            out(1, dados[0])
            out(1, dados[1])
            out(1, dados[2])
            """, SourceLanguage.Python);
        Assert.Equal(new[] { 0, 7, 9 }, o.Out1);
    }

    [Fact]
    public void Ternary_WithCalls_AndShortCircuitInsideConditions()
    {
        Outcome o = Run("""
            u8 n = 0;
            u8 conta() { n++; return n; }
            void main() {
                u8 x = inp(1);
                u8 r = x > 2 ? conta() : conta() + 10;
                out(1, r);
                out(1, n);
                if (x > 100 || conta() == 2) out(1, 1);
                out(1, n);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 1 });
        Assert.Equal(new[] { 11, 1, 1, 2 }, o.Out1);
    }

    [Fact]
    public void WhileWithInputCondition_ReadsTheInputEachIteration()
    {
        // IN 1 nunca muda aqui (só o teste mexe); o laço lê a porta de novo a cada volta e termina por 'passos'
        Outcome o = Run("""
            void main() {
                u8 passos = 0;
                while (inp(1) && passos < 4) {
                    passos++;
                }
                out(1, passos);
            }
            """, SourceLanguage.C, inputs: new Dictionary<int, byte> { [1] = 9 });
        Assert.Equal(new[] { 4 }, o.Out1);
    }

    [Fact]
    public void PrototypeBeforeUse_AndMainNotFirst()
    {
        Outcome o = Run("""
            u8 triplo(u8 x);
            void main() { out(1, triplo(7)); }
            u8 triplo(u8 x) { return x * 3; }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 21 }, o.Out1);
    }

    [Fact]
    public void LocalsInDifferentBlocks_MayReuseTheSameName()
    {
        Outcome o = Run("""
            void main() {
                u8 total = 0;
                for (u8 i = 0; i < 3; i++) { total += i; }
                for (u8 i = 10; i < 13; i++) { total += i; }
                { u8 x = 5; total += x; }
                { u8 x = 6; total += x; }
                out(1, total);
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 3 + 33 + 11 }, o.Out1);
    }

    [Fact]
    public void BigStraightLineProgram_UsingRamForEverything()
    {
        // mais variáveis que registradores e uma expressão com todas elas
        Outcome o = Run("""
            void main() {
                u8 a = 1, b = 2, c = 3, d = 4, e = 5, f = 6, g = 7, h = 8, i = 9, j = 10, k = 11, l = 12;
                out(1, a + b + c + d + e + f + g + h + i + j + k + l);
                out(1, (a + b) * (c + d) + (e + f) * (g + h));
            }
            """, SourceLanguage.C);
        Assert.Equal(new[] { 78, 3 * 7 + 11 * 15 }, o.Out1);
    }

    [Fact]
    public void Python_ElifChain_WhileTrueBreak_AndNestedFunctionCalls()
    {
        Outcome o = Run("""
            def nivel(x):
                if x < 10:
                    return 0
                elif x < 100:
                    return 1
                elif x < 200:
                    return 2
                else:
                    return 3

            def soma(a, b):
                return a + b

            i = 0
            total = 0
            while True:
                total = soma(total, nivel(i * 40))
                i += 1
                if i > 6:
                    break
            out(1, total)
            """, SourceLanguage.Python);
        // i*40 = 0,40,80,120,160,200,240 -> 0,1,1,2,2,3,3
        Assert.Equal(new[] { 12 }, o.Out1);
    }
}
