namespace Wwpu.Core;

/// <summary>
/// Variantes de hardware suportadas pelo simulador da WWPU Mini.
/// </summary>
public enum CpuVariant
{
    /// <summary>CPU base com 20 instruções principais e E/S de uso geral.</summary>
    Normal = 0,

    /// <summary>CPU base conectada ao subsistema gráfico 4BAGP pelas portas de E/S.</summary>
    Gpu = 1,

    /// <summary>Variante estendida com STRX e LODX para acesso indireto à RAM.</summary>
    Network = 2
}

/// <summary>
/// Origem do endereço indireto usado por STRX/LODX na variante Network (Apêndice B10).
/// </summary>
public enum IndirectAddressMode
{
    /// <summary>Padrão do hardware reportado: último byte escrito na porta OUT 6.</summary>
    Port6 = 0,

    /// <summary>Conforme a descrição abstrata do relatório: conteúdo do registrador Rj.</summary>
    Register = 1
}
