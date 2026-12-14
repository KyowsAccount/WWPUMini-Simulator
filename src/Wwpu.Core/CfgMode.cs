using System.Collections.Generic;

namespace Wwpu.Core;

/// <summary>Modos do vetor CFG; o valor é o índice do bit (SPEC §4). O bit 7 é reservado.</summary>
public enum CfgMode : byte
{
    ZeroReg = 0,
    FlagsLock = 1,
    Debug = 2,
    RomMode = 3,
    IgnoreJmps = 4,
    RcwCram = 5,
    SafeMode = 6,
    Reserved = 7
}

public static class CfgBits
{
    /// <summary>Nome de cada bit do CFG (o bit 7 ainda não tem função definida pelo autor).</summary>
    public static readonly string[] Names = { "ZeroReg", "FlagsLock", "Debug", "RomMode", "IgnoreJMPs", "RCWCRAM", "SafeMode", "Bit7" };

    public static bool IsOn(byte cfg, CfgMode mode) => (cfg & (1 << (int)mode)) != 0;

    public static byte With(byte cfg, CfgMode mode, bool state) =>
        state ? (byte)(cfg | (1 << (int)mode)) : (byte)(cfg & ~(1 << (int)mode) & 0xFF);

    /// <summary>Máscara de um modo (um único bit ligado).</summary>
    public static byte Mask(CfgMode mode) => (byte)(1 << (int)mode);

    /// <summary>Máscara com os modos listados ligados.</summary>
    public static byte Mask(params CfgMode[] modes)
    {
        int value = 0;
        foreach (CfgMode mode in modes)
        {
            value |= 1 << (int)mode;
        }

        return (byte)value;
    }

    /// <summary>Valor do CFG em texto que o montador entende de volta: "0", "ZeroReg|SafeMode", "Bit7"...</summary>
    public static string Format(int value)
    {
        if (value == 0)
        {
            return "0";
        }

        List<string> on = new();
        for (int bit = 0; bit < 8; bit++)
        {
            if ((value & (1 << bit)) != 0)
            {
                on.Add(Names[bit]);
            }
        }

        return string.Join("|", on);
    }
}
