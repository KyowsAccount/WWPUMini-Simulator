namespace Wwpu.Compiler;

/// <summary>Aritmética de 8 bits sem sinal, igual à da máquina (usada para dobrar constantes).</summary>
internal static class ConstMath
{
    /// <summary>Resultado de "a op b", ou null se não existir (operador desconhecido ou divisão por zero).</summary>
    public static int? Apply(string op, int a, int b)
    {
        switch (op)
        {
            case "+": return (a + b) & 0xFF;
            case "-": return (a - b) & 0xFF;
            case "*": return (a * b) & 0xFF;
            case "/": return b == 0 ? null : a / b;
            case "%": return b == 0 ? null : a % b;
            case "&": return a & b;
            case "|": return a | b;
            case "^": return a ^ b;
            case "<<": return b >= 8 ? 0 : (a << b) & 0xFF;
            case ">>": return b >= 8 ? 0 : a >> b;
            case "==": return a == b ? 1 : 0;
            case "!=": return a != b ? 1 : 0;
            case "<": return a < b ? 1 : 0;
            case "<=": return a <= b ? 1 : 0;
            case ">": return a > b ? 1 : 0;
            case ">=": return a >= b ? 1 : 0;
            case "&&": return a != 0 && b != 0 ? 1 : 0;
            case "||": return a != 0 || b != 0 ? 1 : 0;
            default: return null;
        }
    }
}
