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
    public static bool IsOn(byte cfg, CfgMode mode) => (cfg & (1 << (int)mode)) != 0;

    public static byte With(byte cfg, CfgMode mode, bool state) =>
        state ? (byte)(cfg | (1 << (int)mode)) : (byte)(cfg & ~(1 << (int)mode) & 0xFF);
}
