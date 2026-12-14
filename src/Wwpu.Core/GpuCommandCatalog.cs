using System;
using System.Collections.Generic;
using System.Linq;

namespace Wwpu.Core;

/// <summary>
/// Os operandos generalizados da 4BAGP (autor, 14/12/2026): o nome da instrução diz qual é. Prefixo C = Clear, prefixo M =
/// Move Buffer (buffer → display); a exceção é CHR, em que o C é de Character. Sem C nem M, a instrução escreve no buffer (DRW, PND, CHR); o display de número é o
/// único sem buffer, então NMB escreve direto nele (Display). PXD e NMD só leem.
/// </summary>
public enum GpuOperand { WriteBuffer, Clear, MoveBuffer, Display, Read }

/// <summary>Em que parte da GPU a instrução age: o próprio comando define o alvo do operando.</summary>
public enum GpuTarget { Video, Char, Number, Everything }

public sealed record GpuCommandInfo(
    GpuCommandKind Kind,
    GpuOperand Operand,
    GpuTarget Target,
    string Where,
    string Summary,
    bool OperandFormatOpen = false)
{
    public string Name => Kind.ToString().ToUpperInvariant();

    public byte DefaultCode => (byte)Kind;
}

/// <summary>As 14 instruções da GPU como a referência da interface e o painel de portas as mostram.</summary>
public static class GpuCommandCatalog
{
    public static IReadOnlyList<GpuCommandInfo> All { get; } = new GpuCommandInfo[]
    {
        new(GpuCommandKind.Drw, GpuOperand.WriteBuffer, GpuTarget.Video, "buffer de vídeo",
            "Desenha no buffer de vídeo a linha de (x0,y0) a (x1,y1) pelo algoritmo de Bresenham. A tela só muda com MBS."),
        new(GpuCommandKind.Chr, GpuOperand.WriteBuffer, GpuTarget.Char, "buffer de caracteres",
            "Põe um caractere no buffer de caracteres. O display só muda com MBC.", OperandFormatOpen: true),
        new(GpuCommandKind.Nmb, GpuOperand.Display, GpuTarget.Number, "display de número, sem buffer",
            "Mostra um número no display de número, direto: ele não tem buffer.", OperandFormatOpen: true),
        new(GpuCommandKind.Mbs, GpuOperand.MoveBuffer, GpuTarget.Video, "buffer de vídeo → tela",
            "Puxa o buffer de vídeo para a tela. O buffer continua como está (CSB limpa)."),
        new(GpuCommandKind.Mbc, GpuOperand.MoveBuffer, GpuTarget.Char, "buffer de caracteres → display de caracteres",
            "Puxa o buffer de caracteres para o display de caracteres. O buffer continua (CCB limpa)."),
        new(GpuCommandKind.Csc, GpuOperand.Clear, GpuTarget.Video, "tela",
            "Limpa a tela."),
        new(GpuCommandKind.Csb, GpuOperand.Clear, GpuTarget.Video, "buffer de vídeo",
            "Limpa o buffer de vídeo."),
        new(GpuCommandKind.Cch, GpuOperand.Clear, GpuTarget.Char, "display de caracteres",
            "Limpa o display de caracteres."),
        new(GpuCommandKind.Ccb, GpuOperand.Clear, GpuTarget.Char, "buffer de caracteres",
            "Limpa o buffer de caracteres."),
        new(GpuCommandKind.Cnb, GpuOperand.Clear, GpuTarget.Number, "display de número",
            "Limpa o display de número."),
        new(GpuCommandKind.Pxd, GpuOperand.Read, GpuTarget.Video, "buffer de vídeo → IN 1",
            "Lê o pixel (x0,y0) do buffer de vídeo: 0 ou 1 em IN 1."),
        new(GpuCommandKind.Nmd, GpuOperand.Read, GpuTarget.Number, "display de número → IN 1",
            "Lê o número do display de número em IN 1.", OperandFormatOpen: true),
        new(GpuCommandKind.Cev, GpuOperand.Clear, GpuTarget.Everything, "tela, buffers e displays",
            "Limpa tudo: tela, buffer de vídeo, buffer e display de caracteres e display de número."),
        new(GpuCommandKind.Pnd, GpuOperand.WriteBuffer, GpuTarget.Video, "buffer de vídeo",
            "Liga um único ponto (x0,y0) no buffer de vídeo (nas fotos a etiqueta é PNT)."),
    };

    public static GpuCommandInfo Find(string name) =>
        All.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Comando de GPU desconhecido: " + name, nameof(name));

    /// <summary>Papel curto da instrução: operando e alvo, como "Move Buffer: buffer de vídeo → tela".</summary>
    public static string Describe(GpuCommandKind kind)
    {
        GpuCommandInfo? c = All.FirstOrDefault(i => i.Kind == kind);
        if (c is null)
        {
            return "comando não mapeado";
        }

        string operand = c.Operand switch
        {
            GpuOperand.WriteBuffer => "Escreve no buffer",
            GpuOperand.Clear => "Clear",
            GpuOperand.MoveBuffer => "Move Buffer",
            GpuOperand.Display => "Display",
            _ => "Leitura",
        };
        return $"{operand}: {c.Where}";
    }

    /// <summary>Texto da referência (F1): os três operandos e as 14 instruções, uma por linha.</summary>
    public static string Guide { get; } =
        "Comandos da variante GPU, escritos em OUT 6 (x1, x0, y1 e y0 vão em OUT 2, 3, 4 e 5; PXD e NMD respondem em IN 1). " +
        "Três operandos generalizados, e é a instrução que diz o alvo de cada um: Clear (prefixo C), Move Buffer (prefixo M, buffer → display) e Display. " +
        "Quem não começa com C nem M escreve no buffer; só o display de número não tem buffer. Os códigos 1 a 14 são provisórios.\n" +
        string.Join("\n", All.Select(c => $"{c.Name} ({c.DefaultCode}): {c.Summary}{(c.OperandFormatOpen ? " (formato do operando provisório)" : string.Empty)}"));
}
