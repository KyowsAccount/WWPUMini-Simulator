using System.IO;
using System.Linq;
using Wwpu.Core;
using Xunit;

namespace Wwpu.Tests;

/// <summary>Lógica de sessão do simulador (montar/carregar, traces, breakpoints, CSV) testada sem a interface.</summary>
public sealed class SimulatorHostTests
{
    private static SimulatorHost Loaded(string source, CpuVariant variant = CpuVariant.Normal)
    {
        SimulatorHost host = new SimulatorHost(variant);
        Assert.True(host.AssembleAndLoad(source).Success);
        return host;
    }

    [Fact]
    public void AssembleAndLoad_Success_LoadsProgramResetsAndRaisesEvents()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        int assembled = 0;
        int changed = 0;
        host.ProgramAssembled += _ => assembled++;
        host.StateChanged += () => changed++;

        AssemblyResult result = host.AssembleAndLoad("LDI R1, 5\nHLT");

        Assert.True(result.Success);
        Assert.Same(result, host.LastAssembly);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 1, 5), host.Cpu.ReadProgramWord(0));
        Assert.Equal((1, 1), (assembled, changed));
    }

    [Fact]
    public void AssembleAndLoad_Error_KeepsThePreviousProgram()
    {
        SimulatorHost host = Loaded("LDI R1, 5\nHLT");
        int assembled = 0;
        host.ProgramAssembled += r => assembled += r.Success ? 0 : 1;

        AssemblyResult bad = host.AssembleAndLoad("FOO R1");

        Assert.False(bad.Success);
        Assert.Equal(1, assembled);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 1, 5), host.Cpu.ReadProgramWord(0));
    }

    [Fact]
    public void Step_RecordsTrace_AndRaisesSteppedAndStateChanged()
    {
        SimulatorHost host = Loaded("LDI R1, 5\nHLT");
        int stepped = 0;
        int changed = 0;
        host.Stepped += _ => stepped++;
        host.StateChanged += () => changed++;

        StepTrace trace = host.Step();

        Assert.Same(trace, host.LastTrace);
        Assert.Single(host.Traces);
        Assert.Equal(5, host.Cpu.GetRegister(1));
        Assert.Equal((1, 1), (stepped, changed));
        Assert.NotNull(host.PreviousSnapshot);
        Assert.Equal(0, host.PreviousSnapshot!.Registers[1]);
    }

    [Fact]
    public void Traces_AreCappedAtMaxTraceLines_KeepingTheNewest()
    {
        SimulatorHost host = Loaded("loop: JMP loop");
        for (int i = 0; i < SimulatorHost.MaxTraceLines + 50; i++)
        {
            host.Step();
        }

        Assert.Equal(SimulatorHost.MaxTraceLines, host.Traces.Count);
        Assert.Equal(51, host.Traces[0].Cycle);
    }

    [Fact]
    public void OutHistory_KeepsTheMostRecentFirst_UpToTheLimit()
    {
        SimulatorHost host = Loaded("loop: ADI R1, 1\nOUT 1, R1\nJMP loop");
        for (int i = 0; i < 300; i++)
        {
            host.Step();
        }

        Assert.Equal(SimulatorHost.MaxOutHistory, host.OutHistory.Count);
        Assert.Equal(host.Cpu.GetOutput(1), host.OutHistory[0].Value);
        Assert.True(host.OutHistory[0].Cycle > host.OutHistory[1].Cycle);
    }

    // ---------- RunBatch: lote de ciclos com o motivo da parada ----------

    [Fact]
    public void RunBatch_StopsAtBreakpoint_ButNeverAtTheStartingPc()
    {
        SimulatorHost host = Loaded("LDI R1, 0\nloop: ADI R1, 1\nJMP loop");
        host.ToggleBreakpoint(1);

        BatchResult first = host.RunBatch(100, stopOnBreakpoint: true, stopOnDebugMode: true);
        Assert.Equal((1, StopReason.Breakpoint, 1), (first.Traces.Count, first.Reason, (int)host.Cpu.Pc));

        // Parado em cima do breakpoint: retomar executa a instrução e só para na próxima volta.
        BatchResult second = host.RunBatch(100, stopOnBreakpoint: true, stopOnDebugMode: true);
        Assert.Equal((2, StopReason.Breakpoint, 1), (second.Traces.Count, second.Reason, (int)host.Cpu.Pc));
    }

    [Fact]
    public void RunBatch_ReportsHalted_AndHaltedCpuRunsNothing()
    {
        SimulatorHost host = Loaded("NOP\nHLT");
        BatchResult result = host.RunBatch(100, true, true);
        Assert.Equal((2, StopReason.Halted), (result.Traces.Count, result.Reason));

        int changed = 0;
        host.StateChanged += () => changed++;
        BatchResult again = host.RunBatch(100, true, true);
        Assert.Equal((0, StopReason.Halted, 0), (again.Traces.Count, again.Reason, changed));
    }

    [Fact]
    public void RunBatch_BreakpointOnTheHltAddress_StopsBeforeItAndHaltsOnResume()
    {
        SimulatorHost host = Loaded("NOP\nHLT");
        host.ToggleBreakpoint(1);
        Assert.Equal(StopReason.Breakpoint, host.RunBatch(10, true, true).Reason);
        Assert.Equal(StopReason.Halted, host.RunBatch(10, true, true).Reason);
    }

    [Fact]
    public void RunBatch_DebugMode_StopsOnlyWhenAskedTo()
    {
        SimulatorHost host = Loaded("CFG Debug\nNOP\nNOP\nHLT");
        BatchResult stops = host.RunBatch(100, true, stopOnDebugMode: true);
        Assert.Equal((1, StopReason.DebugMode), (stops.Traces.Count, stops.Reason));

        BatchResult ignores = host.RunBatch(100, true, stopOnDebugMode: false);
        Assert.Equal(StopReason.Halted, ignores.Reason);
    }

    [Fact]
    public void RunBatch_WithDebugAlreadyOn_ExecutesNothing_OnlyStepAdvances()
    {
        // SPEC §4: Debug pausa o clock automático; a CPU avança apenas por Step. CFG 4 liga o Debug, CFG 0 desliga.
        SimulatorHost host = Loaded("CFG 4\nLDI R1, 42\nCFG 0\nADI R1, 1\nHLT");

        BatchResult turnsOn = host.RunBatch(5, true, stopOnDebugMode: true);
        Assert.Equal((1, StopReason.DebugMode, 1L), (turnsOn.Traces.Count, turnsOn.Reason, host.Cpu.Cycles));

        BatchResult blocked = host.RunBatch(5, true, stopOnDebugMode: true);
        Assert.Equal((0, StopReason.DebugMode, 1L), (blocked.Traces.Count, blocked.Reason, host.Cpu.Cycles));

        host.Step();
        host.Step();
        Assert.Equal(3L, host.Cpu.Cycles);
        Assert.False(host.Cpu.IsCfgOn(CfgMode.Debug));

        BatchResult rest = host.RunBatch(5, true, stopOnDebugMode: true);
        Assert.Equal((2, StopReason.Halted, 5L), (rest.Traces.Count, rest.Reason, host.Cpu.Cycles));
        Assert.Equal(43, host.Cpu.GetRegister(1));
    }

    [Fact]
    public void RunBatch_HaltedWithDebugOn_ReportsHalted()
    {
        SimulatorHost host = Loaded("CFG 4\nHLT");
        host.RunBatch(1, true, true);
        host.Step();
        Assert.Equal(StopReason.Halted, host.RunBatch(5, true, true).Reason);
    }

    [Fact]
    public void RunBatch_CycleLimit_IsTheNormalWayAFrameBatchEnds()
    {
        SimulatorHost host = Loaded("loop: JMP loop");
        BatchResult result = host.RunBatch(7, true, true);
        Assert.Equal((7, StopReason.CycleLimit), (result.Traces.Count, result.Reason));
        Assert.Equal(7, host.Cpu.Cycles);
    }

    [Fact]
    public void RunBatch_RaisesStateChangedOnce_AndDisplayChangedPerGpuTrace()
    {
        SimulatorHost host = Loaded(
            "LDI R1, 1\nOUT 3, R1\nOUT 5, R1\nLDI R2, 14\nOUT 6, R2\nOUT 6, R2\nHLT", CpuVariant.Gpu);
        int changed = 0;
        int display = 0;
        host.StateChanged += () => changed++;
        host.DisplayChanged += () => display++;

        BatchResult result = host.RunBatch(100, true, true);

        Assert.Equal(StopReason.Halted, result.Reason);
        Assert.Equal(1, changed);
        Assert.Equal(2, display); // PND disparado duas vezes
    }

    [Fact]
    public void ToggleBreakpoint_AddsAndRemoves_AndRaisesStateChanged()
    {
        SimulatorHost host = Loaded("NOP\nHLT");
        int changed = 0;
        host.StateChanged += () => changed++;

        host.ToggleBreakpoint(1);
        Assert.Contains((byte)1, host.Breakpoints);
        host.ToggleBreakpoint(1);
        Assert.Empty(host.Breakpoints);
        Assert.Equal(2, changed);
    }

    [Fact]
    public void GetCurrentPcLine1Based_FollowsTheAssembledSource()
    {
        SimulatorHost host = Loaded("; comentário\n    LDI R1, 1\n\n    HLT");
        Assert.Equal(2, host.GetCurrentPcLine1Based());
        host.Step();
        Assert.Equal(4, host.GetCurrentPcLine1Based());
    }

    [Fact]
    public void LoadHex_LoadsWords_AndReturnsTheDisassembly()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        string hex = HexLoader.Export(new[] { Isa.EncodeImmediate(Opcode.Ldi, 2, 9), Isa.EncodeSimple(Opcode.Hlt) });

        HexLoadResult result = host.LoadHex(hex, out string source);

        Assert.True(result.Success);
        Assert.Equal("LDI R2, 9\nHLT", source);
        Assert.Null(host.LastAssembly);
        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 2, 9), host.Cpu.ReadProgramWord(0));
    }

    [Fact]
    public void LoadedHex_MapsEachAddressToItsLineInTheDisassembly()
    {
        // O editor mostra a desmontagem (uma linha por palavra): PC, breakpoints e a coluna Linha da PM dependem do mapa.
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        string hex = "; duas palavras\n" + HexLoader.Export(new[] { T.Ldi(1, 42), T.Hlt() });
        Assert.True(host.LoadHex(hex, out string source).Success);
        Assert.Equal("LDI R1, 42\nHLT", source);

        Assert.Equal(new int?[] { 1, 2, null }, new[] { host.GetSourceLine(0), host.GetSourceLine(1), host.GetSourceLine(2) });
        Assert.Equal(new int?[] { null, 0, 1, null }, new[] { host.GetProgramAddress(0), host.GetProgramAddress(1), host.GetProgramAddress(2), host.GetProgramAddress(3) });
        Assert.Equal(1, host.GetCurrentPcLine1Based());
        host.Step();
        Assert.Equal(2, host.GetCurrentPcLine1Based());
    }

    [Fact]
    public void FailedHexLoad_KeepsTheMappingOfTheProgramThatIsStillLoaded()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.LoadHex(HexLoader.Export(new[] { T.Ldi(1, 42), T.Hlt() }), out _);

        HexLoadResult bad = host.LoadHex("ZZZZ", out string source);

        Assert.False(bad.Success);
        Assert.Equal(string.Empty, source);
        Assert.Equal((1, 2, 1), (host.GetSourceLine(0), host.GetSourceLine(1), host.GetProgramAddress(2)));
    }

    [Fact]
    public void AssembledProgram_StillMapsBySourceLine_AfterAHexWasLoadedBefore()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.LoadHex(HexLoader.Export(new[] { T.Ldi(1, 42), T.Hlt() }), out _);
        Assert.True(host.AssembleAndLoad("; c\n\nLDI R1, 1\nHLT").Success);

        Assert.Equal((3, 4, null), (host.GetSourceLine(0), host.GetSourceLine(1), host.GetSourceLine(2)));
        Assert.Equal((0, null), (host.GetProgramAddress(3), host.GetProgramAddress(1)));
    }

    [Fact]
    public void ExportTracesCsv_QuotesFieldsThatContainCommas()
    {
        SimulatorHost host = Loaded("ADD R1, R2, R3\nHLT");
        host.Step();

        string[] lines = host.ExportTracesCsv().Split('\n', System.StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Ciclo,Instrucao,", lines[0]);
        Assert.Contains("\"ADD R1, R2, R3\"", lines[1]);
    }

    [Fact]
    public void FormatTraceChanges_DescribesRegisterFlagsRamPortAndHalt()
    {
        SimulatorHost host = Loaded("LDI R1, 255\nADI R1, 1\nSTR R1, [3]\nOUT 2, R1\nHLT");
        string[] changes = Enumerable.Range(0, 5).Select(_ => SimulatorHost.FormatTraceChanges(host.Step())).ToArray();

        Assert.Contains("R1+R0=255(0xFF)", changes[0]);
        Assert.Contains("F[OF=1,ZF=1,PF=0,NF=0]", changes[1]);
        Assert.Contains("RAM[3]=0x00", changes[2]);
        Assert.Contains("OUT2=0x00", changes[3]);
        Assert.Contains("HLT", changes[4]);
    }

    [Fact]
    public void Reset_ClearsTracesAndHistory_KeepsTheProgram()
    {
        SimulatorHost host = Loaded("LDI R1, 5\nHLT");
        host.Step();
        host.Reset();

        Assert.Empty(host.Traces);
        Assert.Null(host.LastTrace);
        Assert.Equal(0, host.Cpu.GetRegister(1));
        Assert.Equal(Isa.EncodeImmediate(Opcode.Ldi, 1, 5), host.Cpu.ReadProgramWord(0));
    }

    [Fact]
    public void SetVariant_SwitchesTheCpuVariant()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        host.SetVariant(CpuVariant.Network);
        Assert.Equal(CpuVariant.Network, host.Cpu.Options.Variant);
    }

    // ---------- tabela de comandos da GPU a partir de caminhos candidatos ----------

    private static string TempJson(string content)
    {
        string path = Path.Combine(Path.GetTempPath(), $"wwpu_gpu_{System.Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void GpuCommandTable_LoadFirstExisting_PicksTheFirstValidFile_IgnoringEmptyAndMissingPaths()
    {
        string valid = TempJson("{\"provisional\": false, \"commands\": [{\"code\": 5, \"name\": \"PND\"}]}");
        try
        {
            GpuCommandTable table = GpuCommandTable.LoadFirstExisting(new[] { "", "/nao/existe.json", valid });
            Assert.Equal(GpuCommandKind.Pnd, table.Resolve(5).Kind);
            Assert.False(table.IsProvisional);
        }
        finally
        {
            File.Delete(valid);
        }
    }

    [Fact]
    public void UnloadProgram_EmptiesTheProgramMemory_AndResetsTheCpu()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        Assert.True(host.AssembleAndLoad("    LDI R1, 5\n    STR R1, [3]\n    HLT").Success);
        host.RunBatch(10, false, false);
        Assert.True(host.Cpu.Halted);

        host.UnloadProgram();
        Assert.False(host.Cpu.Halted);
        Assert.Equal(0, host.Cpu.Pc);
        Assert.Equal(0, host.Cpu.ReadProgramWord(0));                 // NOP
        Assert.Equal(0, host.Cpu.ReadProgramWord(2));
        Assert.Equal(256, host.Cpu.ProgramMemorySize);
        host.RunBatch(20, false, false);
        Assert.False(host.Cpu.Halted);                                 // sem programa: só NOPs, nada de HLT nem RAM escrita
        Assert.Equal(0, host.Cpu.ReadRam(3));
        Assert.Null(host.LastAssembly);
    }

    [Fact]
    public void RunBatch_LongBatch_ExecutesEverythingButKeepsOnlyTheLastLogLines()
    {
        SimulatorHost host = new SimulatorHost(CpuVariant.Normal);
        Assert.True(host.AssembleAndLoad("    LDI R1, 1\nloop:\n    ADI R1, 1\n    JMP loop").Success);
        BatchResult result = host.RunBatch(50_000, stopOnBreakpoint: false, stopOnDebugMode: false);
        Assert.Equal(StopReason.CycleLimit, result.Reason);
        Assert.Equal(50_000, host.Cpu.Cycles);                                  // executou tudo
        Assert.Equal(SimulatorHost.MaxTraceLines, result.Traces.Count);         // mas só devolve as últimas linhas do log
        Assert.Equal(50_000, result.Traces[^1].Cycle);                          // e a última é a do último ciclo
        Assert.Equal(50_000 - SimulatorHost.MaxTraceLines + 1, result.Traces[0].Cycle);
    }

    [Fact]
    public void GpuCommandTable_LoadFirstExisting_InvalidJsonFallsToNextCandidate_ThenToDefault()
    {
        string broken = TempJson("{ isso não é json");
        string valid = TempJson("{\"commands\": [{\"code\": 7, \"name\": \"DRW\"}]}");
        try
        {
            Assert.Equal(GpuCommandKind.Drw, GpuCommandTable.LoadFirstExisting(new[] { broken, valid }).Resolve(7).Kind);
            Assert.Same(GpuCommandTable.Default, GpuCommandTable.LoadFirstExisting(new[] { broken }));
            Assert.Same(GpuCommandTable.Default, GpuCommandTable.LoadFirstExisting(new string[0]));
        }
        finally
        {
            File.Delete(broken);
            File.Delete(valid);
        }
    }
}
