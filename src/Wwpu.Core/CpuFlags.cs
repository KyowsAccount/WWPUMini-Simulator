namespace Wwpu.Core;

/// <summary>Flags guardados da CPU (SPEC §3). !OF e !ZF são derivados.</summary>
public readonly record struct CpuFlags(bool Of, bool Zf, bool Pf, bool Nf)
{
    public bool NotOf => !Of;

    public bool NotZf => !Zf;

    /// <summary>Avalia o seletor de 3 bits do BRC; 0 e 7 (reservados) nunca desviam.</summary>
    public bool EvaluateBrc(byte selector) => selector switch
    {
        (byte)BrcCondition.Of => Of,
        (byte)BrcCondition.NotOf => NotOf,
        (byte)BrcCondition.Zf => Zf,
        (byte)BrcCondition.NotZf => NotZf,
        (byte)BrcCondition.Pf => Pf,
        (byte)BrcCondition.Nf => Nf,
        _ => false
    };
}
