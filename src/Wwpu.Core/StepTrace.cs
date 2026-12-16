using System.Collections.Immutable;

namespace Wwpu.Core;

public enum RamAccessKind
{
    Read,
    Write
}

public enum PortDirection
{
    Input,
    Output
}

/// <summary>Leitura de registrador na instrução. <c>Value</c> é o valor visto pela CPU (0 se ZeroReg forçou zero).</summary>
public sealed record RegisterRead(int Index, byte Value, bool ForcedZero);

/// <summary>Escrita em registrador. <c>Applied</c> é falso quando ignorada (ZeroReg em R0).</summary>
public sealed record RegisterWrite(int Index, byte Value, bool Applied, bool R0Latched = false);

/// <summary>
/// Acesso à RAM. Leitura: <c>ValueIn</c> = byte da célula, <c>ValueOut</c> = byte devolvido à CPU.
/// Escrita: <c>ValueIn</c> = byte apresentado, <c>ValueOut</c> = byte presente na célula depois.
/// <c>Applied</c> indica que a célula foi alterada.
/// </summary>
public sealed record RamAccess(
    RamAccessKind Kind,
    int Address,
    byte ValueIn,
    byte ValueOut,
    bool Applied,
    bool Indirect);

/// <summary>Acesso a porta de E/S. <c>Valid</c> é falso para portas fora de IN 1..5 / OUT 1..6.</summary>
public sealed record PortAccess(PortDirection Direction, int Port, byte Value, bool Valid);

/// <summary>Resumo da operação da ALU na instrução.</summary>
public sealed record AluTrace(
    Opcode Operation,
    byte InputA,
    byte InputB,
    int RawResult,
    byte ByteResult,
    byte WrittenByte,
    bool Saturated,
    bool FlagsUpdated);

/// <summary>Comando da GPU 4BAGP disparado pela instrução (preenchido na variante GPU).</summary>
public sealed record GpuEvent(
    byte Command,
    GpuCommandKind Kind,
    string Name,
    byte X0,
    byte Y0,
    byte X1,
    byte Y1,
    bool IsStub = false,
    byte? ReturnValue = null);

/// <summary>Registro imutável do que mudou em uma chamada de <see cref="WwpuCpu.Step"/>.</summary>
public sealed record StepTrace
{
    /// <summary>Número do ciclo desta instrução (começa em 1); não avança se a CPU já estava em HLT.</summary>
    public long Cycle { get; init; }

    public long InstructionCount { get; init; }

    public int PcBefore { get; init; }

    public int PcAfter { get; init; }

    public ushort Word { get; init; }

    public required DecodedInstruction Decoded { get; init; }

    /// <summary>Falso quando a CPU já estava em HLT e nada foi executado.</summary>
    public bool Executed { get; init; }

    public AluTrace? Alu { get; init; }

    public ImmutableArray<RegisterRead> RegisterReads { get; init; } = ImmutableArray<RegisterRead>.Empty;

    public RegisterWrite? RegisterWrite { get; init; }

    public RamAccess? Ram { get; init; }

    public PortAccess? Port { get; init; }

    public GpuEvent? Gpu { get; init; }

    /// <summary>Verdadeiro quando JMP/BRC efetivamente desviou o PC.</summary>
    public bool BranchTaken { get; init; }

    public CpuFlags FlagsBefore { get; init; }

    public CpuFlags FlagsAfter { get; init; }

    public byte CfgBefore { get; init; }

    public byte CfgAfter { get; init; }

    public bool HaltedAfter { get; init; }

    public ImmutableArray<string> Warnings { get; init; } = ImmutableArray<string>.Empty;
}

/// <summary>Cópia imutável do estado completo da CPU (para UI e "Estado completo").</summary>
public sealed record CpuSnapshot(
    int Pc,
    ImmutableArray<byte> Registers,
    ImmutableArray<byte> Ram,
    ImmutableArray<ushort> ProgramMemory,
    ImmutableArray<byte> Inputs,
    ImmutableArray<byte> Outputs,
    CpuFlags Flags,
    byte Cfg,
    bool Halted,
    long Cycles,
    long Instructions,
    byte Page = 0,
    byte Bank = 0);
