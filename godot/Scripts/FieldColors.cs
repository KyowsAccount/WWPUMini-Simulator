using Wwpu.Core;

namespace Wwpu.GodotApp;

/// <summary>Cor de cada tipo de campo da palavra de 16 bits (inspetor e referência usam as mesmas).</summary>
public static class FieldColors
{
    public static string Hex(FieldKind kind) => kind switch
    {
        FieldKind.Opcode => "#82aaff",
        FieldKind.RegA or FieldKind.Port or FieldKind.Flag or FieldKind.Mode => "#7fdbca",
        FieldKind.RegB => "#f78c6c",
        FieldKind.RegD => "#54d17a",
        FieldKind.Immediate or FieldKind.Target or FieldKind.RamAddress or FieldKind.State => "#f6c177",
        _ => "#98a1aa"
    };

    public static string Name(FieldKind kind) => kind switch
    {
        FieldKind.Opcode => "azul",
        FieldKind.RegA or FieldKind.Port or FieldKind.Flag or FieldKind.Mode => "ciano",
        FieldKind.RegB => "laranja",
        FieldKind.RegD => "verde",
        _ => "amarelo"
    };
}
