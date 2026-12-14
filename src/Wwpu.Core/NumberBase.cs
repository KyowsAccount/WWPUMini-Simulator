using System;
using System.Globalization;
using System.Linq;

namespace Wwpu.Core;

/// <summary>Seletor global de base numérica dos painéis de inspeção (SPEC §8).</summary>
public enum NumberBase
{
    Decimal = 0,
    Hexadecimal = 1,
    Binary = 2,
    Signed = 3
}

public static class NumberFormatter
{
    public static string FormatByte(byte value, NumberBase numberBase) => numberBase switch
    {
        NumberBase.Decimal => value.ToString(CultureInfo.InvariantCulture),
        NumberBase.Hexadecimal => $"0x{value:X2}",
        NumberBase.Binary => $"0b{Convert.ToString(value, 2).PadLeft(8, '0')}",
        NumberBase.Signed => unchecked((sbyte)value).ToString(CultureInfo.InvariantCulture),
        _ => value.ToString(CultureInfo.InvariantCulture)
    };

    /// <summary>Endereço (PC, PM): segue a base escolhida, mas nunca tem sinal (em "Com sinal" mostra o decimal).</summary>
    public static string FormatAddress(int address, NumberBase numberBase)
    {
        if (address <= 255)
        {
            return FormatByte((byte)address, numberBase == NumberBase.Signed ? NumberBase.Decimal : numberBase);
        }

        // Memória de programa ou RAM com mais de 256 posições: campos mais largos
        return numberBase switch
        {
            NumberBase.Hexadecimal => $"0x{address:X4}",
            NumberBase.Binary => "0b" + Convert.ToString(address, 2).PadLeft(16, '0'),
            _ => address.ToString(CultureInfo.InvariantCulture)
        };
    }

    /// <summary>Endereço de 0 a 65535 em decimal, 0x... ou 0b....</summary>
    public static bool TryParseAddress(string text, out int result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string s = text.Trim().Replace("_", "", StringComparison.Ordinal);
        try
        {
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                result = Convert.ToInt32(s[2..], 16);
            }
            else if (s.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
            {
                result = Convert.ToInt32(s[2..], 2);
            }
            else if (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out result))
            {
                return false;
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            return false;
        }

        return result is >= 0 and <= 65535;
    }

    public static string FormatWord(ushort value, NumberBase numberBase) => numberBase switch
    {
        NumberBase.Decimal => value.ToString(CultureInfo.InvariantCulture),
        NumberBase.Hexadecimal => $"0x{value:X4}",
        NumberBase.Binary => FormatBinary16(value),
        NumberBase.Signed => unchecked((short)value).ToString(CultureInfo.InvariantCulture),
        _ => $"0x{value:X4}"
    };

    public static string FormatBinary8(byte value) =>
        Convert.ToString(value, 2).PadLeft(8, '0');

    public static string FormatBinary9(int value)
    {
        string raw = Convert.ToString(value & 0x1FF, 2).PadLeft(9, '0');
        return $"{raw[..1]}_{raw[1..5]}_{raw[5..]}";
    }

    public static string FormatBinary16(ushort value)
    {
        // Agrupa nas fronteiras dos campos do layout (opcode, A, B, D), vindas do núcleo.
        string raw = Convert.ToString(value, 2).PadLeft(16, '0');
        return string.Join(" ", Array.ConvertAll(
            Isa.FieldSpans(InstructionFormat.Alu3).ToArray(),
            span => raw.Substring(15 - span.Hi, span.Hi - span.Lo + 1)));
    }

    public static char ToAsciiChar(byte value) =>
        value >= 0x20 && value <= 0x7E ? (char)value : '.';

    /// <summary>Aceita decimal, signed (-128..255), 0x.. ou 0b.. para edição de bytes na UI.</summary>
    public static bool TryParseByte(string text, out byte result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return byte.TryParse(s[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out result);
        }

        if (s.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            string bits = s[2..].Replace("_", "", StringComparison.Ordinal);
            if (bits.Length == 0 || bits.Length > 8)
            {
                return false;
            }

            int acc = 0;
            for (int i = 0; i < bits.Length; i++)
            {
                char c = bits[i];
                if (c != '0' && c != '1')
                {
                    return false;
                }

                acc = (acc << 1) | (c - '0');
            }

            result = (byte)acc;
            return true;
        }

        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
        {
            if (num >= 0 && num <= 255)
            {
                result = (byte)num;
                return true;
            }

            if (num >= -128 && num <= -1)
            {
                result = unchecked((byte)(sbyte)num);
                return true;
            }
        }

        return false;
    }
}
