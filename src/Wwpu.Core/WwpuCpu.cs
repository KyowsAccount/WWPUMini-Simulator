using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Wwpu.Core;

/// <summary>
/// Núcleo da CPU WWPU Mini: determinístico, sem dependência do Godot.
/// <see cref="Step"/> executa uma instrução e devolve um <see cref="StepTrace"/>.
/// </summary>
public sealed class WwpuCpu
{
    /// <summary>Tamanho padrão da memória de programa e de cada página (PAGE): 256 palavras.</summary>
    public const int ProgramSize = 256;

    /// <summary>Maior memória de programa: 256 páginas de 256 palavras (decisão do autor, 14/12/2026: sem limite de 256).</summary>
    public const int MaxProgramSize = 65536;

    /// <summary>RAM da WWPU Mini (padrão).</summary>
    public const int StandardRamSize = 128;

    /// <summary>Maior RAM estendida: 256 bancos de 256 bytes.</summary>
    public const int MaxRamSize = 65536;

    public const int RegisterCount = 8;
    public const int InputPortCount = 5;
    public const int OutputPortCount = 6;

    private ushort[] _program = new ushort[ProgramSize];
    private byte[] _ram = new byte[StandardRamSize];
    private readonly byte[] _registers = new byte[RegisterCount];
    private readonly byte[] _inputs = new byte[InputPortCount + 1];   // índices 1..5
    private readonly byte[] _outputs = new byte[OutputPortCount + 1]; // índices 1..6

    private int _pc;
    private byte _page;   // byte alto dos alvos de JMP/BRC (instrução PAGE)
    private byte _bank;   // banco de 256 bytes da RAM (instrução BANK)
    private byte _cfg;
    private CpuFlags _flags;
    private bool _halted;
    private long _cycles;
    private long _instructions;

    private SimulatorOptions _options = new SimulatorOptions();

    public WwpuCpu(SimulatorOptions? options = null)
    {
        Options = options ?? new SimulatorOptions();
    }

    /// <summary>Subsistema gráfico 4BAGP conectado às portas na variante <see cref="CpuVariant.Gpu"/>.</summary>
    public Gpu4Bagp Gpu { get; } = new Gpu4Bagp();

    /// <summary>
    /// Opções/hipóteses ativas. Podem ser trocadas entre passos (ex.: variante). Trocar <see cref="SimulatorOptions.RamSize"/>
    /// aloca uma RAM nova, zerada.
    /// </summary>
    public SimulatorOptions Options
    {
        get => _options;
        set
        {
            ValidateRamSize(value.RamSize);
            if (value.RamSize != _ram.Length)
            {
                _ram = new byte[value.RamSize];
            }

            _options = value;
        }
    }

    /// <summary>Tamanho da RAM em bytes (128 por padrão).</summary>
    public int RamSize => _ram.Length;

    /// <summary>Tamanho da memória de programa: 256 palavras ou o programa arredondado para páginas de 256 (até 65.536).</summary>
    public int ProgramMemorySize => _program.Length;

    private static void ValidateRamSize(int size)
    {
        if (size < StandardRamSize || size > MaxRamSize || (size & (size - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "A RAM tem de ser uma potência de 2 entre 128 e 65536 bytes.");
        }
    }

    public int Pc => _pc;

    public CpuFlags Flags => _flags;

    public byte Cfg => _cfg;

    public bool Halted => _halted;

    public long Cycles => _cycles;

    public long Instructions => _instructions;

    public bool IsCfgOn(CfgMode mode) => CfgBits.IsOn(_cfg, mode);

    /// <summary>
    /// Reset (B3): zera PC, registradores, RAM, flags, CFG, portas, GPU, contadores e halt.
    /// A memória de programa é preservada.
    /// </summary>
    public void Reset()
    {
        _pc = 0;
        _page = 0;
        _bank = 0;
        _cfg = 0;
        _flags = default;
        _halted = false;
        _cycles = 0;
        _instructions = 0;
        Array.Clear(_registers);
        Array.Clear(_ram);
        Array.Clear(_inputs);
        Array.Clear(_outputs);
        Gpu.Reset();
    }

    /// <summary>
    /// Limpa a memória de programa e carrega as palavras a partir do endereço 0. Não faz Reset. A memória tem 256 palavras
    /// ou, se o programa for maior, o número de palavras arredondado para páginas de 256 (até 65.536).
    /// </summary>
    public void LoadProgram(IReadOnlyList<ushort> words)
    {
        if (words.Count > MaxProgramSize)
        {
            throw new ArgumentException($"Programa com {words.Count} palavras excede {MaxProgramSize}.", nameof(words));
        }

        int size = Math.Max(ProgramSize, (words.Count + ProgramSize - 1) / ProgramSize * ProgramSize);
        _program = new ushort[size];
        for (int i = 0; i < words.Count; i++)
        {
            _program[i] = words[i];
        }
    }

    public ushort ReadProgramWord(int address) => _program[address % _program.Length];

    /// <summary>Valor bruto guardado no registrador (ignora ZeroReg).</summary>
    public byte GetRegister(int index) => _registers[index];

    /// <summary>Acesso de bancada/UI: escreve direto no registrador.</summary>
    public void SetRegister(int index, byte value) => _registers[index] = value;

    public byte ReadRam(int address) => _ram[address];

    /// <summary>Acesso de bancada/UI: escreve direto na RAM, sem modos CFG.</summary>
    public void WriteRam(int address, byte value) => _ram[address] = value;

    /// <summary>Define o valor da entrada IN 1..5 (pino externo).</summary>
    public void SetInput(int port, byte value)
    {
        if (port < 1 || port > InputPortCount)
        {
            throw new ArgumentOutOfRangeException(nameof(port), port, "Esperado 1..5.");
        }

        _inputs[port] = value;
    }

    public byte GetInput(int port) => _inputs[port];

    public byte GetOutput(int port) => _outputs[port];

    /// <summary>Modo bancada: liga/desliga um bit do CFG à mão (qualquer um dos 8, o bit 7 inclusive).</summary>
    public void SetCfg(CfgMode mode, bool state) => _cfg = CfgBits.With(_cfg, mode, state);

    /// <summary>Cópia imutável do estado. <paramref name="includeMemory"/> falso deixa RAM e PM vazias (barato: uma por passo).</summary>
    public CpuSnapshot Snapshot(bool includeMemory = true) => new CpuSnapshot(
        _pc,
        ImmutableArray.Create(_registers),
        includeMemory ? ImmutableArray.Create(_ram) : ImmutableArray<byte>.Empty,
        includeMemory ? ImmutableArray.Create(_program) : ImmutableArray<ushort>.Empty,
        ImmutableArray.Create(_inputs),
        ImmutableArray.Create(_outputs),
        _flags,
        _cfg,
        _halted,
        _cycles,
        _instructions,
        _page,
        _bank);

    private sealed class StepContext
    {
        public readonly List<string> Warnings = new List<string>();
        public readonly List<RegisterRead> Reads = new List<RegisterRead>();
        public RegisterWrite? RegisterWrite;
        public AluTrace? Alu;
        public RamAccess? Ram;
        public PortAccess? Port;
        public GpuEvent? Gpu;
        public bool BranchTaken;
        public int NextPc;
    }

    /// <summary>Executa uma instrução. Em HLT devolve um trace com <c>Executed = false</c> sem alterar o estado.</summary>
    public StepTrace Step()
    {
        int pcBefore = _pc;
        ushort word = _program[_pc];
        DecodedInstruction decoded = Isa.Decode(word);
        CpuFlags flagsBefore = _flags;
        byte cfgBefore = _cfg;

        if (_halted)
        {
            return new StepTrace
            {
                Cycle = _cycles,
                InstructionCount = _instructions,
                PcBefore = pcBefore,
                PcAfter = pcBefore,
                Word = word,
                Decoded = decoded,
                Executed = false,
                FlagsBefore = flagsBefore,
                FlagsAfter = flagsBefore,
                CfgBefore = cfgBefore,
                CfgAfter = cfgBefore,
                HaltedAfter = true,
                Warnings = ImmutableArray.Create("CPU em HLT: use Reset() para continuar.")
            };
        }

        StepContext ctx = new StepContext { NextPc = (_pc + 1) % _program.Length };
        Execute(decoded, ctx);

        _pc = ctx.NextPc;
        _cycles++;
        _instructions++;

        return new StepTrace
        {
            Cycle = _cycles,
            InstructionCount = _instructions,
            PcBefore = pcBefore,
            PcAfter = _pc,
            Word = word,
            Decoded = decoded,
            Executed = true,
            Alu = ctx.Alu,
            RegisterReads = ctx.Reads.ToImmutableArray(),
            RegisterWrite = ctx.RegisterWrite,
            Ram = ctx.Ram,
            Port = ctx.Port,
            Gpu = ctx.Gpu,
            BranchTaken = ctx.BranchTaken,
            FlagsBefore = flagsBefore,
            FlagsAfter = _flags,
            CfgBefore = cfgBefore,
            CfgAfter = _cfg,
            HaltedAfter = _halted,
            Warnings = ctx.Warnings.ToImmutableArray()
        };
    }

    private void Execute(DecodedInstruction d, StepContext ctx)
    {
        bool indirect = d.IsDefined && (d.Opcode == Opcode.Strx || d.Opcode == Opcode.Lodx);
        if (!d.IsDefined || (indirect && Options.Variant != CpuVariant.Network))
        {
            string name = d.IsDefined ? d.Mnemonic + " fora da variante Network" : $"opcode indefinido {d.OpcodeValue:B5}";
            if (Options.UndefinedOpcodeActsAsNop)
            {
                ctx.Warnings.Add($"{name}: executado como NOP.");
            }
            else
            {
                ctx.Warnings.Add($"{name}: CPU parada.");
                _halted = true;
                ctx.NextPc = _pc;
            }

            return;
        }

        Opcode op = d.Opcode;
        switch (op)
        {
            case Opcode.Nop:
                break;

            case Opcode.Add:
            case Opcode.Sub:
            case Opcode.And:
            case Opcode.Or:
            case Opcode.Xor:
            case Opcode.Nand:
            case Opcode.Nor:
            case Opcode.Xnor:
            {
                byte a = ReadRegister(d.A, ctx);
                byte b = ReadRegister(d.B, ctx);
                ExecuteAlu(op, a, b, d.D, ctx);
                break;
            }

            case Opcode.Adi:
            case Opcode.Sui:
            {
                byte a = ReadRegister(d.A, ctx);
                ExecuteAlu(op, a, d.Imm8, d.A, ctx);
                break;
            }

            case Opcode.Str:
                ctx.Ram = RamWrite(DirectRamAddress(d.Imm8), ReadRegister(d.A, ctx), false);
                break;

            case Opcode.Lod:
            {
                RamAccess access = RamRead(DirectRamAddress(d.Imm8), false);
                ctx.Ram = access;
                WriteRegister(d.A, access.ValueOut, ctx);
                break;
            }

            case Opcode.In:
            {
                int port = d.Port;
                bool valid = port >= 1 && port <= InputPortCount;
                byte value = valid ? _inputs[port] : (byte)0;
                if (!valid)
                {
                    ctx.Warnings.Add($"IN: porta {port} inválida (esperado 1..5); lido 0.");
                }

                ctx.Port = new PortAccess(PortDirection.Input, port, value, valid);
                WriteRegister(d.D, value, ctx);
                break;
            }

            case Opcode.Out:
            {
                int port = d.Port;
                byte value = ReadRegister(d.B, ctx);
                bool valid = port >= 1 && port <= OutputPortCount;
                if (valid)
                {
                    _outputs[port] = value;
                    if (port == 1 && value == 255 && Options.Variant == CpuVariant.Network)
                    {
                        // Rede (autor): 255 na saída 1 limpa as entradas de rede (1 = usuário, 2 = rede).
                        _inputs[1] = 0;
                        _inputs[2] = 0;
                    }

                    if (port == 6 && Options.Variant == CpuVariant.Gpu)
                    {
                        GpuExecutionResult gpuRes = Gpu.Execute(
                            rawCommand: (byte)(value & 0x0F),
                            rawX0: (byte)(_outputs[3] & 0x0F),
                            rawY0: (byte)(_outputs[5] & 0x0F),
                            rawX1: (byte)(_outputs[2] & 0x0F),
                            rawY1: (byte)(_outputs[4] & 0x0F));
                        ctx.Gpu = gpuRes.Event;
                        if (gpuRes.Event.ReturnValue.HasValue)
                        {
                            _inputs[1] = gpuRes.Event.ReturnValue.Value;
                        }

                        if (!string.IsNullOrEmpty(gpuRes.Warning))
                        {
                            ctx.Warnings.Add(gpuRes.Warning);
                        }
                    }
                }
                else
                {
                    ctx.Warnings.Add($"OUT: porta {port} inválida (esperado 1..6); escrita ignorada.");
                }

                ctx.Port = new PortAccess(PortDirection.Output, port, value, valid);
                break;
            }

            case Opcode.Jmp:
                Branch(true, d.Target, ctx);
                break;

            case Opcode.Brc:
                Branch(_flags.EvaluateBrc(d.Cond), d.Target, ctx);
                break;

            case Opcode.Ldi:
                WriteRegister(d.A, d.Imm8, ctx);
                break;

            case Opcode.Mov:
                WriteRegister(d.D, ReadRegister(d.A, ctx), ctx);
                break;

            case Opcode.Hlt:
                _halted = true;
                ctx.NextPc = _pc; // B3: o PC permanece na instrução HLT
                break;

            case Opcode.Cfg:
                _cfg = d.Imm8; // o imediato substitui todos os modos de uma vez
                break;

            case Opcode.Page:
                _page = d.Imm8; // não mexe nos flags e não é afetada por IgnoreJMPs
                break;

            case Opcode.Bank:
                _bank = d.Imm8;
                break;

            case Opcode.Strx:
            {
                byte value = ReadRegister(d.A, ctx);
                if (TryResolveIndirect(d, ctx, out int address))
                {
                    ctx.Ram = RamWrite(address, value, true);
                }

                break;
            }

            case Opcode.Lodx:
            {
                byte value = 0;
                if (TryResolveIndirect(d, ctx, out int address))
                {
                    RamAccess access = RamRead(address, true);
                    ctx.Ram = access;
                    value = access.ValueOut;
                }

                WriteRegister(d.A, value, ctx);
                break;
            }
        }
    }

    private void ExecuteAlu(Opcode op, byte a, byte b, int destination, StepContext ctx)
    {
        AluResult result = Alu.Compute(op, a, b);
        // SafeMode satura só o carry real de ADD/ADI; nas demais o 9º bit é sempre 1 e não indica estouro.
        bool saturate = IsCfgOn(CfgMode.SafeMode)
            && result.Flags.Of
            && (op == Opcode.Add || op == Opcode.Adi);
        byte written = saturate ? (byte)255 : result.R;

        bool flagsUpdated = !IsCfgOn(CfgMode.FlagsLock);
        if (flagsUpdated)
        {
            _flags = saturate && !Options.SafeModeFlagsUseRawResult
                ? Alu.ComputeFlags(0x100 | written)
                : result.Flags;
        }

        ctx.Alu = new AluTrace(op, a, b, result.Q, result.R, written, saturate, flagsUpdated);
        WriteRegister(destination, written, ctx);
    }

    private void Branch(bool condition, byte target, StepContext ctx)
    {
        if (condition && !IsCfgOn(CfgMode.IgnoreJmps))
        {
            ctx.NextPc = ((_page << 8) | target) % _program.Length; // com 256 palavras o byte alto se perde: nada muda
            ctx.BranchTaken = true;
        }
    }

    private byte ReadRegister(int index, StepContext ctx)
    {
        bool forced = index == 0 && IsCfgOn(CfgMode.ZeroReg);
        byte value = forced ? (byte)0 : _registers[index];
        ctx.Reads.Add(new RegisterRead(index, value, forced));
        return value;
    }

    private void WriteRegister(int index, byte value, StepContext ctx)
    {
        bool zeroReg = IsCfgOn(CfgMode.ZeroReg);
        bool applied = !(index == 0 && zeroReg);
        bool r0Latched = false;
        if (applied)
        {
            _registers[index] = value;
            if (!zeroReg && index != 0)
            {
                _registers[0] = value; // autor: com ZeroReg desligado, R0 captura todo resultado escrito no banco
                r0Latched = true;
            }
        }

        ctx.RegisterWrite = new RegisterWrite(index, value, applied, r0Latched);
    }

    /// <summary>Endereço efetivo de STR/LOD: o banco (BANK) fornece o byte alto; com 128 bytes ele e o bit 15 somem na máscara.</summary>
    private int DirectRamAddress(int a8) => ((_bank << 8) | a8) & (_ram.Length - 1);

    private RamAccess RamRead(int address, bool indirect)
    {
        byte raw = _ram[address];
        byte returned = raw;
        bool cleared = false;
        if (IsCfgOn(CfgMode.RcwCram))
        {
            returned = 0;
            if (Options.RcwCramReadClearsCell && !IsCfgOn(CfgMode.RomMode))
            {
                _ram[address] = 0;
                cleared = raw != 0;
            }
        }

        return new RamAccess(RamAccessKind.Read, address, raw, returned, cleared, indirect);
    }

    private RamAccess RamWrite(int address, byte value, bool indirect)
    {
        bool rom = IsCfgOn(CfgMode.RomMode);
        bool rcw = IsCfgOn(CfgMode.RcwCram);
        if (rom && (!rcw || Options.RomModeOverridesRcwCramWrite))
        {
            return new RamAccess(RamAccessKind.Write, address, value, _ram[address], false, indirect);
        }

        byte stored = rcw ? (byte)0 : value;
        _ram[address] = stored;
        return new RamAccess(RamAccessKind.Write, address, value, stored, true, indirect);
    }

    private bool TryResolveIndirect(DecodedInstruction d, StepContext ctx, out int address)
    {
        int raw = Options.IndirectMode == IndirectAddressMode.Port6
            ? _outputs[6]
            : ReadRegister(d.B, ctx);
        int full = (_bank << 8) | raw; // o banco (BANK) fornece o byte alto

        if (full >= _ram.Length)
        {
            if (Options.MaskIndirectRamAddress)
            {
                full &= _ram.Length - 1;
            }
            else
            {
                ctx.Warnings.Add($"{d.Mnemonic}: endereço {full} fora de 0..{_ram.Length - 1}; acesso ignorado.");
                address = 0;
                return false;
            }
        }

        address = full;
        return true;
    }
}
