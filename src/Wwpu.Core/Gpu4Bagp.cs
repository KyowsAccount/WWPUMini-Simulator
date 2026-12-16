using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.Json;

namespace Wwpu.Core;

/// <summary>Os 14 comandos documentados da 4BAGP (SPEC §7 / Tabela 7).</summary>
public enum GpuCommandKind
{
    Unknown = 0,
    Drw = 1,
    Chr = 2,
    Nmb = 3,
    Mbs = 4,
    Mbc = 5,
    Csc = 6,
    Csb = 7,
    Cch = 8,
    Ccb = 9,
    Cnb = 10,
    Pxd = 11,
    Nmd = 12,
    Cev = 13,
    Pnd = 14
}

/// <summary>
/// Tabela editável que mapeia códigos de 4 bits (0..15) para os comandos da 4BAGP.
/// Os códigos 1..14 padrão são provisórios (Apêndice B8) e podem ser substituídos por <c>gpu_commands.json</c>.
/// </summary>
public sealed class GpuCommandTable
{
    private readonly GpuCommandKind[] _kinds = new GpuCommandKind[16];
    private readonly string[] _names = new string[16];

    private GpuCommandTable(bool isProvisional)
    {
        IsProvisional = isProvisional;
        for (int i = 0; i < 16; i++)
        {
            _kinds[i] = GpuCommandKind.Unknown;
            _names[i] = $"CMD_{i}";
        }
    }

    public bool IsProvisional { get; }

    public static GpuCommandTable Default { get; } = CreateDefault();

    /// <summary>O código (0..15) em que a tabela põe o comando; false se o comando não está na tabela.</summary>
    public bool TryGetCode(GpuCommandKind kind, out byte code)
    {
        for (int i = 0; i < 16; i++)
        {
            if (_kinds[i] == kind)
            {
                code = (byte)i;
                return true;
            }
        }

        code = 0;
        return false;
    }

    public (GpuCommandKind Kind, string Name) Resolve(byte code)
    {
        int idx = code & 0x0F;
        return (_kinds[idx], _names[idx]);
    }

    /// <summary>
    /// Carrega a primeira tabela válida entre os caminhos candidatos (vazios, ausentes ou com JSON inválido
    /// são pulados). Sem nenhuma válida, devolve <see cref="Default"/>.
    /// </summary>
    public static GpuCommandTable LoadFirstExisting(IEnumerable<string?> candidatePaths)
    {
        foreach (string? path in candidatePaths)
        {
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
            {
                continue;
            }

            try
            {
                return LoadFromJson(System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8));
            }
            catch (Exception ex) when (ex is JsonException or System.IO.IOException or InvalidOperationException)
            {
                // JSON inválido ou ilegível: tenta o próximo candidato.
            }
        }

        return Default;
    }

    public static GpuCommandTable LoadFromJson(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        bool provisional = !root.TryGetProperty("provisional", out JsonElement provEl) || provEl.GetBoolean();
        GpuCommandTable table = new GpuCommandTable(provisional);

        if (root.TryGetProperty("commands", out JsonElement cmds) && cmds.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in cmds.EnumerateArray())
            {
                if (!item.TryGetProperty("code", out JsonElement codeEl)
                    || !item.TryGetProperty("name", out JsonElement nameEl)
                    || !codeEl.TryGetInt32(out int code)
                    || code < 0
                    || code > 15)
                {
                    continue;
                }

                string? rawName = nameEl.GetString()?.Trim();
                if (string.IsNullOrEmpty(rawName))
                {
                    continue;
                }

                GpuCommandKind kind = ParseKind(rawName);
                table._kinds[code] = kind;
                table._names[code] = rawName.ToUpperInvariant();
            }
        }

        return table;
    }

    private static GpuCommandTable CreateDefault()
    {
        GpuCommandTable table = new GpuCommandTable(isProvisional: true);
        for (int code = 1; code <= 14; code++)
        {
            GpuCommandKind kind = (GpuCommandKind)code;
            table._kinds[code] = kind;
            table._names[code] = kind.ToString().ToUpperInvariant();
        }

        return table;
    }

    private static GpuCommandKind ParseKind(string name)
    {
        if (name.Equals("PNT", StringComparison.OrdinalIgnoreCase))
        {
            return GpuCommandKind.Pnd;
        }

        return Enum.TryParse<GpuCommandKind>(name, ignoreCase: true, out GpuCommandKind parsed)
            ? parsed
            : GpuCommandKind.Unknown;
    }
}

public sealed record GpuExecutionResult(GpuEvent Event, string? Warning);

public sealed record GpuSnapshot(
    ImmutableArray<bool> Screen,
    ImmutableArray<bool> VideoBuffer,
    string CharBufferText,
    string CharDisplayText,
    int? NumberDisplayValue,
    GpuEvent? LastEvent);

/// <summary>
/// Subsistema gráfico 4BAGP (16×16 pixels com tela e buffer de vídeo separados).
/// Totalmente determinístico e livre de dependências do Godot.
/// </summary>
public sealed class Gpu4Bagp
{
    public const int Width = 16;
    public const int Height = 16;
    public const int PixelCount = Width * Height;

    private readonly bool[] _screen = new bool[PixelCount];
    private readonly bool[] _videoBuffer = new bool[PixelCount];

    public Gpu4Bagp(GpuCommandTable? commandTable = null)
    {
        CommandTable = commandTable ?? GpuCommandTable.Default;
    }

    public GpuCommandTable CommandTable { get; set; }

    public ReadOnlySpan<bool> ScreenPixels => _screen;

    public ReadOnlySpan<bool> VideoBufferPixels => _videoBuffer;

    public string CharBufferText { get; private set; } = string.Empty;

    public string CharDisplayText { get; private set; } = string.Empty;

    public int? NumberDisplayValue { get; private set; }

    public GpuEvent? LastEvent { get; private set; }

    public bool GetScreenPixel(int x, int y) => _screen[(y & 0xF) * Width + (x & 0xF)];

    public bool GetVideoBufferPixel(int x, int y) => _videoBuffer[(y & 0xF) * Width + (x & 0xF)];

    public void Reset()
    {
        Array.Clear(_screen);
        Array.Clear(_videoBuffer);
        CharBufferText = string.Empty;
        CharDisplayText = string.Empty;
        NumberDisplayValue = null;
        LastEvent = null;
    }

    public GpuSnapshot Snapshot() => new GpuSnapshot(
        ImmutableArray.Create(_screen),
        ImmutableArray.Create(_videoBuffer),
        CharBufferText,
        CharDisplayText,
        NumberDisplayValue,
        LastEvent);

    /// <summary>
    /// Executa um comando da 4BAGP (disparado ao escrever na porta OUT 6 na variante GPU).
    /// Coordenadas e comando são mascarados para 4 bits (&amp; 0xF).
    /// </summary>
    public GpuExecutionResult Execute(byte rawCommand, byte rawX0, byte rawY0, byte rawX1, byte rawY1)
    {
        byte cmd = (byte)(rawCommand & 0x0F);
        byte x0 = (byte)(rawX0 & 0x0F);
        byte y0 = (byte)(rawY0 & 0x0F);
        byte x1 = (byte)(rawX1 & 0x0F);
        byte y1 = (byte)(rawY1 & 0x0F);

        (GpuCommandKind kind, string name) = CommandTable.Resolve(cmd);
        bool isStub = false;
        byte? returnValue = null;
        string? warning = null;

        switch (kind)
        {
            case GpuCommandKind.Pnd:
                _videoBuffer[y0 * Width + x0] = true;
                break;

            case GpuCommandKind.Drw:
                DrawBresenhamLine(x0, y0, x1, y1);
                break;

            case GpuCommandKind.Mbs:
                Array.Copy(_videoBuffer, _screen, PixelCount);
                break;

            case GpuCommandKind.Csc:
                Array.Clear(_screen);
                break;

            case GpuCommandKind.Csb:
                Array.Clear(_videoBuffer);
                break;

            case GpuCommandKind.Cev:
                Array.Clear(_screen);
                Array.Clear(_videoBuffer);
                CharBufferText = string.Empty;
                CharDisplayText = string.Empty;
                NumberDisplayValue = null;
                break;

            case GpuCommandKind.Pxd:
                returnValue = _videoBuffer[y0 * Width + x0] ? (byte)1 : (byte)0;
                break;

            // Caractere e número (autor, 14/12/2026): MBC/CCH/CCB/CNB não têm operando a decidir e estão completos.
            // CHR, NMB e NMD seguem com o formato do operando provisório (stub) até o autor definir os campos.
            case GpuCommandKind.Chr:
                isStub = true;
                // formato provisório: o código ASCII é (x1 << 4) | x0 (o mesmo par de portas do NMB); fora de 32..126 aparece '?'
                int code = (x1 << 4) | x0;
                char shown = code is >= 32 and <= 126 ? (char)code : '?';
                CharBufferText = CharBufferText.Length >= 16 ? CharBufferText[1..] + shown : CharBufferText + shown;
                warning = StubWarning(name, cmd);
                break;

            case GpuCommandKind.Mbc:
                CharDisplayText = CharBufferText;
                break;

            case GpuCommandKind.Cch:
                CharDisplayText = string.Empty;
                break;

            case GpuCommandKind.Ccb:
                CharBufferText = string.Empty;
                break;

            case GpuCommandKind.Nmb:
                isStub = true;
                NumberDisplayValue = (x1 << 4) | x0;
                warning = StubWarning(name, cmd);
                break;

            case GpuCommandKind.Cnb:
                NumberDisplayValue = null;
                break;

            case GpuCommandKind.Nmd:
                isStub = true;
                returnValue = (byte)(NumberDisplayValue ?? 0);
                warning = StubWarning(name, cmd);
                break;

            default:
                warning = $"GPU: código de comando {cmd} não mapeado.";
                break;
        }

        GpuEvent ev = new GpuEvent(cmd, kind, name, x0, y0, x1, y1, isStub, returnValue);
        LastEvent = ev;
        return new GpuExecutionResult(ev, warning);
    }

    private void DrawBresenhamLine(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        int x = x0;
        int y = y0;
        while (true)
        {
            _videoBuffer[y * Width + x] = true;
            if (x == x1 && y == y1)
            {
                break;
            }

            int e2 = 2 * err;
            if (e2 >= dy)
            {
                err += dy;
                x += sx;
            }

            if (e2 <= dx)
            {
                err += dx;
                y += sy;
            }
        }
    }

    private static string StubWarning(string name, byte cmd) =>
        $"GPU stub: {name} (código {cmd}) — formato do operando provisório, a definir pelo autor (Apêndice B8).";
}
