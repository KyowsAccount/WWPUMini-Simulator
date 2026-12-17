using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>A frase "o que o último passo fez" sai do StepTrace real: cada caso monta, executa e confere o texto.</summary>
public sealed class StepExplainerTests
{
    /// <summary>Monta o programa, executa <paramref name="passos"/> instruções e explica a última.</summary>
    private static string Explica(string fonte, int passos, CpuVariant variante = CpuVariant.Gpu)
    {
        SimulatorHost host = new SimulatorHost(variante);
        AssemblyResult montado = host.AssembleAndLoad(fonte);
        Assert.True(montado.Success, string.Join("; ", montado.Errors.Select(e => e.Message)));
        StepTrace trace = host.Step();
        for (int i = 1; i < passos; i++)
        {
            trace = host.Step();
        }

        return StepExplainer.Describe(trace, NumberBase.Decimal, host.GetReverseLabels());
    }

    [Theory]
    [InlineData("LDI R1, 5\nLDI R2, 3\nADD R1, R2, R3", "R1 (5) + R2 (3) = 8. Guardou em R3.")]
    [InlineData("LDI R1, 250\nLDI R2, 10\nADD R1, R2, R3", "R1 (250) + R2 (10) = 260, que não cabe em 8 bits: ficou 4. Guardou em R3.")]
    [InlineData("LDI R1, 10\nLDI R2, 3\nSUB R1, R2, R3", "R1 (10) − R2 (3) = 7. Guardou em R3.")]
    [InlineData("LDI R1, 3\nLDI R2, 10\nSUB R1, R2, R3", "R1 (3) − R2 (10) dá negativo: deu a volta e ficou 249. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nAND R1, R2, R3", "R1 (12) AND R2 (10) = 8. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nOR R1, R2, R3", "R1 (12) OR R2 (10) = 14. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nXOR R1, R2, R3", "R1 (12) XOR R2 (10) = 6. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nNAND R1, R2, R3", "R1 (12) NAND R2 (10) = 247. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nNOR R1, R2, R3", "R1 (12) NOR R2 (10) = 241. Guardou em R3.")]
    [InlineData("LDI R1, 12\nLDI R2, 10\nXNOR R1, R2, R3", "R1 (12) XNOR R2 (10) = 249. Guardou em R3.")]
    public void Ula_com_dois_registradores(string fonte, string esperado) => Assert.Equal(esperado, Explica(fonte, 3));

    [Theory]
    [InlineData("LDI R1, 5\nADI R1, 10", "R1 (5) + 10 = 15. Guardou em R1.")]
    [InlineData("LDI R1, 5\nSUI R1, 1", "R1 (5) − 1 = 4. Guardou em R1.")]
    [InlineData("LDI R1, 0\nSUI R1, 1", "R1 (0) − 1 dá negativo: deu a volta e ficou 255. Guardou em R1.")]
    [InlineData("LDI R1, 255\nADI R1, 1", "R1 (255) + 1 = 256, que não cabe em 8 bits: ficou 0. Guardou em R1.")]
    public void Ula_com_imediato(string fonte, string esperado) => Assert.Equal(esperado, Explica(fonte, 2));

    [Fact]
    public void SafeMode_segura_em_255() => Assert.Equal(
        "R1 (250) + 10 = 260. Passaria de 255 e o SafeMode segurou em 255. Guardou em R1.",
        Explica("LDI R1, 250\nCFG SafeMode\nADI R1, 10", 3));

    [Fact]
    public void FlagsLock_avisa_que_as_flags_nao_mudaram() => Assert.Equal(
        "R1 (5) + 10 = 15. Guardou em R1. As flags não mudaram (FlagsLock).",
        Explica("LDI R1, 5\nCFG FlagsLock\nADI R1, 10", 3));

    [Fact]
    public void ZeroReg_descarta_resultado_em_R0() => Assert.Equal(
        "R1 (5) + R2 (3) = 8. R0 está travado em 0 (ZeroReg), então o resultado foi descartado.",
        Explica("LDI R1, 5\nLDI R2, 3\nCFG ZeroReg\nADD R1, R2, R0", 4));

    [Theory]
    [InlineData("LDI R1, 127", 1, "R1 recebeu 127.")]
    [InlineData("CFG ZeroReg\nLDI R0, 9", 2, "R0 está travado em 0 (ZeroReg), então o 9 foi descartado.")]
    [InlineData("LDI R1, 5\nMOV R1, R2", 2, "R2 recebeu 5, copiado de R1.")]
    [InlineData("LDI R1, 5\nCFG ZeroReg\nMOV R1, R0", 3, "R0 está travado em 0 (ZeroReg), então o 5 foi descartado.")]
    public void Ldi_e_Mov(string fonte, int passos, string esperado) => Assert.Equal(esperado, Explica(fonte, passos));

    [Theory]
    [InlineData("LDI R1, 42\nSTR R1, [5]", 2, "Guardou 42 (de R1) na RAM, no endereço 5.")]
    [InlineData("LDI R1, 42\nCFG RomMode\nSTR R1, [5]", 3, "Tentou guardar 42 na RAM, no endereço 5, mas ela está só para leitura (RomMode).")]
    [InlineData("LDI R1, 42\nCFG RCWCRAM\nSTR R1, [5]", 3, "O modo RCWCRAM está ligado: a RAM recebeu 0 no endereço 5, em vez de 42.")]
    [InlineData("LDI R1, 42\nSTR R1, [5]\nLOD R2, [5]", 3, "Leu 42 da RAM, no endereço 5. R2 recebeu 42.")]
    [InlineData("LDI R1, 42\nSTR R1, [5]\nCFG RCWCRAM\nLOD R2, [5]", 4, "O modo RCWCRAM está ligado: a leitura do endereço 5 devolveu 0. R2 recebeu 0.")]
    [InlineData("LDI R1, 42\nSTR R1, [5]\nCFG ZeroReg\nLOD R0, [5]", 4, "Leu 42 da RAM, no endereço 5. R0 está travado em 0 (ZeroReg), então o valor foi descartado.")]
    public void Ram(string fonte, int passos, string esperado) => Assert.Equal(esperado, Explica(fonte, passos));

    [Theory]
    [InlineData("LDI R1, 14\nSTR R1, [3]\nLDX:\nLDI R2, 3\nOUT 6, R2\nLODX R3", 5, "Leu 14 da RAM, no endereço calculado 3. R3 recebeu 14.")]
    [InlineData("LDI R2, 7\nOUT 6, R2\nLDI R1, 9\nSTRX R1", 4, "Guardou 9 (de R1) na RAM, no endereço calculado 7.")]
    public void Ram_com_endereco_calculado(string fonte, int passos, string esperado) =>
        Assert.Equal(esperado, Explica(fonte, passos, CpuVariant.Network));

    [Theory]
    [InlineData("IN 1, R2", 1, "Leu 0 da entrada 1. R2 recebeu 0.")]
    [InlineData("CFG ZeroReg\nIN 1, R0", 2, "Leu 0 da entrada 1. R0 está travado em 0 (ZeroReg), então o valor foi descartado.")]
    [InlineData("LDI R2, 42\nOUT 1, R2", 2, "Enviou 42 (de R2) para a saída 1.")]
    public void Portas(string fonte, int passos, string esperado) => Assert.Equal(esperado, Explica(fonte, passos));

    [Theory]
    [InlineData(14, "desenhou o ponto (3, 7). Ele aparece na tela no próximo MBS.")]
    [InlineData(1, "desenhou uma linha de (3, 7) até (9, 2). Ela aparece na tela no próximo MBS.")]
    [InlineData(4, "passou o desenho para a tela de lâmpadas.")]
    [InlineData(7, "apagou o desenho em preparo.")]
    public void Gpu(int comando, string fez)
    {
        string fonte = "LDI R1, 3\nOUT 3, R1\nLDI R1, 7\nOUT 5, R1\nLDI R1, 9\nOUT 2, R1\nLDI R1, 2\nOUT 4, R1\n"
            + $"LDI R1, {comando}\nOUT 6, R1";
        Assert.Equal($"A GPU {fez}", Explica(fonte, 10));
    }

    [Theory]
    [InlineData(true, "A GPU olhou o ponto (3, 7): está aceso. A resposta foi para a entrada 1.")]
    [InlineData(false, "A GPU olhou o ponto (3, 7): está apagado. A resposta foi para a entrada 1.")]
    public void Gpu_pergunta_se_o_ponto_esta_aceso(bool aceso, string esperado)
    {
        string desenha = aceso ? "14" : "7";
        string fonte = $"LDI R1, 3\nOUT 3, R1\nLDI R1, 7\nOUT 5, R1\nLDI R1, {desenha}\nOUT 6, R1\nLDI R1, 11\nOUT 6, R1";
        Assert.Equal(esperado, Explica(fonte, 8));
    }

    [Fact]
    public void Gpu_comando_que_nao_existe() => Assert.Equal(
        "O comando 15 não existe na GPU, então nada aconteceu.",
        Explica("LDI R1, 15\nOUT 6, R1", 2));

    [Fact]
    public void Saida_6_fora_da_GPU_e_uma_saida_comum() => Assert.Equal(
        "Enviou 14 (de R1) para a saída 6.",
        Explica("LDI R1, 14\nOUT 6, R1", 2, CpuVariant.Normal));

    [Theory]
    [InlineData("JMP fim\nNOP\nfim: HLT", 1, "Saltou para fim (2).")]
    [InlineData("CFG IgnoreJMPs\nJMP fim\nNOP\nfim: HLT", 2, "Não saltou: o modo IgnoreJMPs está ligado.")]
    [InlineData("LDI R1, 1\nSUI R1, 1\nBRC ZF, fim\nNOP\nfim: HLT", 3, "O último resultado foi zero (ZF), então saltou para fim (4).")]
    [InlineData("LDI R1, 9\nADI R1, 1\nBRC ZF, fim\nNOP\nfim: HLT", 3, "O último resultado não foi zero (ZF), então seguiu em frente.")]
    [InlineData("LDI R1, 9\nADI R1, 1\nBRC NZF, fim\nNOP\nfim: HLT", 3, "O último resultado não foi zero (NZF), então saltou para fim (4).")]
    [InlineData("LDI R1, 1\nSUI R1, 1\nBRC NZF, fim\nNOP\nfim: HLT", 3, "O último resultado foi zero (NZF), então seguiu em frente.")]
    [InlineData("LDI R1, 255\nADI R1, 1\nBRC OF, fim\nNOP\nfim: HLT", 3, "Houve carry (OF), então saltou para fim (4).")]
    [InlineData("LDI R1, 9\nADI R1, 1\nBRC NOF, fim\nNOP\nfim: HLT", 3, "Não houve carry (NOF), então saltou para fim (4).")]
    [InlineData("LDI R1, 200\nADI R1, 1\nBRC PF, fim\nNOP\nfim: HLT", 3, "O bit 7 do resultado está ligado (PF), então saltou para fim (4).")]
    [InlineData("LDI R1, 9\nADI R1, 1\nBRC NF, fim\nNOP\nfim: HLT", 3, "A flag NF está desligada, então seguiu em frente.")]
    [InlineData("LDI R1, 1\nSUI R1, 1\nCFG IgnoreJMPs\nBRC ZF, fim\nNOP\nfim: HLT", 4, "O último resultado foi zero (ZF), mas o modo IgnoreJMPs está ligado: seguiu em frente.")]
    public void Saltos(string fonte, int passos, string esperado) => Assert.Equal(esperado, Explica(fonte, passos));

    [Theory]
    [InlineData("NOP", 1, "NOP: a CPU não fez nada e foi para a próxima.")]
    [InlineData("HLT", 1, "O programa terminou (HLT).")]
    [InlineData("HLT", 2, "A CPU está parada. Reinicie (Ctrl+R) para rodar de novo.")]
    [InlineData("CFG ZeroReg|SafeMode", 1, "Modos ligados agora: ZeroReg e SafeMode.")]
    [InlineData("CFG ZeroReg|RomMode|SafeMode", 1, "Modos ligados agora: ZeroReg, RomMode e SafeMode.")]
    [InlineData("CFG SafeMode", 1, "Modo ligado agora: SafeMode.")]
    [InlineData("CFG 0", 1, "Todos os modos estão desligados.")]
    [InlineData("PAGE 2", 1, "Os próximos saltos vão para a página 2.")]
    [InlineData("BANK 3", 1, "A RAM passou para o banco 3.")]
    public void Controle(string fonte, int passos, string esperado) => Assert.Equal(esperado, Explica(fonte, passos));

    [Theory]
    [InlineData(NumberBase.Hexadecimal, "R1 recebeu 0x7F.")]
    [InlineData(NumberBase.Binary, "R1 recebeu 0b01111111.")]
    public void Usa_a_base_escolhida(NumberBase numberBase, string esperado)
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.AssembleAndLoad("LDI R1, 127");
        Assert.Equal(esperado, StepExplainer.Describe(host.Step(), numberBase));
    }
}
