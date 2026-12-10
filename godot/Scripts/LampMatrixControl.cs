using System;
using Godot;

namespace Wwpu.GodotApp;

/// <summary>
/// Controle único que desenha a grade de lâmpadas em <c>_Draw()</c>
/// e só solicita redesenho (<see cref="CanvasItem.QueueRedraw"/>) quando pixels ou opções mudam.
/// </summary>
public partial class LampMatrixControl : Control
{
    public const int LogicalSide = 16;

    private readonly bool[] _pixels = new bool[LogicalSide * LogicalSide];
    private Texture2D? _lampOff;
    private Texture2D? _lampOn;
    private int _pixelScale = 1; // 1 => 16x16 lâmpadas; 2 => 32x32 lâmpadas
    private int _lampSizePx = 24;
    private bool _showGridLines = true;
    private bool _bloomEnabled = true;

    public LampMatrixControl()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        RefreshMinimumSize();
    }

    public int PixelScale => _pixelScale;

    public int LampSizePx => _lampSizePx;

    public bool ShowGridLines => _showGridLines;

    public bool BloomEnabled => _bloomEnabled;

    public void SetTextures(Texture2D offTexture, Texture2D onTexture)
    {
        _lampOff = offTexture;
        _lampOn = onTexture;
        QueueRedraw();
    }

    public void Configure(int pixelScale, int lampSizePx, bool showGridLines, bool bloomEnabled)
    {
        int validScale = pixelScale == 2 ? 2 : 1;
        int validSize = Math.Clamp(lampSizePx, 8, 32);
        if (_pixelScale == validScale
            && _lampSizePx == validSize
            && _showGridLines == showGridLines
            && _bloomEnabled == bloomEnabled)
        {
            return;
        }

        _pixelScale = validScale;
        _lampSizePx = validSize;
        _showGridLines = showGridLines;
        _bloomEnabled = bloomEnabled;
        RefreshMinimumSize();
        QueueRedraw();
    }

    public void SetPixels(ReadOnlySpan<bool> pixels)
    {
        if (pixels.Length != _pixels.Length)
        {
            throw new ArgumentException($"Esperado {_pixels.Length} pixels.", nameof(pixels));
        }

        bool changed = false;
        for (int i = 0; i < _pixels.Length; i++)
        {
            if (_pixels[i] != pixels[i])
            {
                _pixels[i] = pixels[i];
                changed = true;
            }
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    public void Clear()
    {
        bool changed = false;
        for (int i = 0; i < _pixels.Length; i++)
        {
            if (_pixels[i])
            {
                _pixels[i] = false;
                changed = true;
            }
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    private void RefreshMinimumSize()
    {
        int totalSide = LogicalSide * _pixelScale * _lampSizePx;
        CustomMinimumSize = new Vector2(totalSide, totalSide);
    }

    public override void _Draw()
    {
        if (_lampOff is null || _lampOn is null)
        {
            return;
        }

        int lampSideCount = LogicalSide * _pixelScale;
        float totalPx = lampSideCount * _lampSizePx;
        DrawRect(new Rect2(0, 0, totalPx, totalPx), new Color(0.06f, 0.05f, 0.05f));

        // 1. Lâmpadas (1x1 ou blocos 2x2)
        for (int py = 0; py < LogicalSide; py++)
        {
            for (int px = 0; px < LogicalSide; px++)
            {
                bool lit = _pixels[py * LogicalSide + px];
                Texture2D tex = lit ? _lampOn : _lampOff;

                for (int sy = 0; sy < _pixelScale; sy++)
                {
                    for (int sx = 0; sx < _pixelScale; sx++)
                    {
                        float rx = (px * _pixelScale + sx) * _lampSizePx;
                        float ry = (py * _pixelScale + sy) * _lampSizePx;
                        DrawTextureRect(tex, new Rect2(rx, ry, _lampSizePx, _lampSizePx), false);
                    }
                }
            }
        }

        // 2. Linhas entre lâmpadas (opcional)
        if (_showGridLines)
        {
            Color fineGrid = new Color(0.04f, 0.04f, 0.05f, 0.65f);
            Color blockGrid = new Color(0.02f, 0.02f, 0.03f, 0.85f);
            for (int i = 0; i <= lampSideCount; i++)
            {
                float pos = i * _lampSizePx;
                bool isLogicalBoundary = _pixelScale == 2 && (i % 2 == 0);
                Color lineColor = isLogicalBoundary ? blockGrid : fineGrid;
                float width = isLogicalBoundary ? 1.5f : 1.0f;
                DrawLine(new Vector2(pos, 0), new Vector2(pos, totalPx), lineColor, width);
                DrawLine(new Vector2(0, pos), new Vector2(totalPx, pos), lineColor, width);
            }
        }

        // 3. Brilho / Bloom opcional sobre os pixels acesos
        if (_bloomEnabled)
        {
            float blockSize = _pixelScale * _lampSizePx;
            float outerPad = MathF.Max(2.0f, blockSize * 0.22f);
            float innerPad = MathF.Max(1.0f, blockSize * 0.08f);
            Color outerGlow = new Color(1.00f, 0.68f, 0.16f, 0.14f);
            Color innerGlow = new Color(1.00f, 0.88f, 0.42f, 0.16f);

            for (int py = 0; py < LogicalSide; py++)
            {
                for (int px = 0; px < LogicalSide; px++)
                {
                    if (!_pixels[py * LogicalSide + px])
                    {
                        continue;
                    }

                    float bx = px * blockSize;
                    float by = py * blockSize;
                    DrawRect(new Rect2(bx - outerPad, by - outerPad, blockSize + outerPad * 2f, blockSize + outerPad * 2f), outerGlow);
                    DrawRect(new Rect2(bx - innerPad, by - innerPad, blockSize + innerPad * 2f, blockSize + innerPad * 2f), innerGlow);
                }
            }
        }
    }
}
