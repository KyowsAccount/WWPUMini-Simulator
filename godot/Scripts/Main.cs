using Godot;
using Wwpu.Core;

namespace Wwpu.GodotApp;

public partial class Main : Control
{
    public override void _Ready()
    {
        SimulatorOptions defaultOptions = new SimulatorOptions();
        GD.Print($"WWPU Mini Simulator iniciado (variante padrão: {defaultOptions.Variant}).");
    }
}
