namespace Wwpu.Core;

/// <summary>
/// Opções configuráveis que isolam todas as hipóteses para pontos em aberto (Apêndice B e Anexo A).
/// Veja docs/DECISOES.md para detalhes de cada opção.
/// </summary>
public sealed record SimulatorOptions
{
    /// <summary>Variante da máquina selecionada (Normal, Gpu ou Network).</summary>
    public CpuVariant Variant { get; init; } = CpuVariant.Normal;

    /// <summary>
    /// B4/B6: Quando SafeMode está ligado, calcula OF/ZF/PF/NF sobre o resultado bruto pré-saturação.
    /// </summary>
    public bool SafeModeFlagsUseRawResult { get; init; } = true;

    /// <summary>
    /// B6: Quando RomMode e RCWCRAM estão ativos simultaneamente, RomMode bloqueia a escrita (em vez de gravar 0).
    /// </summary>
    public bool RomModeOverridesRcwCramWrite { get; init; } = true;

    /// <summary>
    /// B6: Quando RCWCRAM está ativo, a leitura devolve 0 sem apagar o byte armazenado na célula.
    /// </summary>
    public bool RcwCramReadClearsCell { get; init; } = false;

    /// <summary>
    /// B10: Origem do endereço indireto em STRX/LODX (Port6 por padrão; Register como alternativa do relatório).
    /// </summary>
    public IndirectAddressMode IndirectMode { get; init; } = IndirectAddressMode.Port6;

    /// <summary>
    /// B10: Mascara endereços indiretos 128..255 com &amp; 0x7F para caber nos 128 bytes da RAM.
    /// </summary>
    public bool MaskIndirectRamAddress { get; init; } = true;

    /// <summary>
    /// Decisão do autor (14/12/2026): tamanho da RAM em bytes. 128 é a RAM da WWPU Mini (padrão); 256, 1024, 4096 e 65536 são
    /// as RAMs estendidas, escolhidas na interface (potência de 2 de 128 a 65536). O endereço efetivo é
    /// <c>((banco &lt;&lt; 8) | a8) &amp; (RamSize - 1)</c>, o que com 128 bytes reproduz o comportamento original.
    /// </summary>
    public int RamSize { get; init; } = 128;

    /// <summary>
    /// Anexo A2: Opcodes não definidos (ou STRX/LODX fora da variante Network) executam como NOP com aviso no trace.
    /// </summary>
    public bool UndefinedOpcodeActsAsNop { get; init; } = true;
}
