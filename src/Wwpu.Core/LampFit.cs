using System;

namespace Wwpu.Core;

/// <summary>Tamanho da lâmpada que deixa a grade inteira visível no espaço disponível.</summary>
public static class LampFit
{
    private const int Step = 2;
    private const int MinSize = 4;

    /// <summary>
    /// Maior tamanho (px, em passos de 2, mínimo 4) com <c>cells</c> lâmpadas por lado cabendo em <c>roomPx</c>,
    /// limitado ao tamanho escolhido pelo usuário. Sem espaço medido (<c>roomPx &lt;= 0</c>) mantém o escolhido.
    /// </summary>
    public static int Size(float roomPx, int cells, int chosen)
    {
        if (roomPx <= 0f)
        {
            return chosen;
        }

        int fit = (int)(roomPx / cells) / Step * Step;
        return Math.Clamp(fit, MinSize, chosen);
    }
}
