using System;
using System.Collections.Generic;
using System.Linq;

namespace Wwpu.Core;

/// <summary>Uma instrução como a referência da interface a mostra. <c>Example</c> é uma linha que o montador aceita.</summary>
public sealed record InstructionInfo(
    Opcode Opcode,
    string Group,
    string Syntax,
    string Summary,
    bool UpdatesFlags,
    string Example,
    CpuVariant? OnlyIn = null)
{
    public string Mnemonic => Opcode.ToString().ToUpperInvariant();

    public InstructionFormat Format => Isa.GetFormat((byte)Opcode);
}

/// <summary>Flag escolhida pelo BRC: número (campo [7:5]), nome e apelido aceitos pelo montador.</summary>
public sealed record FlagInfo(int Code, string Name, string Alias, string Meaning);

/// <summary>Modo do CFG: índice do bit e efeito quando ligado.</summary>
public sealed record ModeInfo(int Bit, string Name, string Effect);

/// <summary>
/// Texto da referência da interface ("como escrever"). Os testes montam cada exemplo, cada flag e cada
/// modo, então este catálogo não pode divergir do montador nem do ISA.
/// </summary>
public static class InstructionCatalog
{
    public static IReadOnlyList<InstructionInfo> All { get; } = new InstructionInfo[]
    {
        new(Opcode.Nop, "Controle", "NOP", "Não faz nada. O PC avança para a próxima instrução.", false, "NOP"),
        new(Opcode.Add, "ALU", "ADD Ra, Rb, Rd", "Rd = Ra + Rb em 8 bits. OF é o 9º bit (carry), ZF indica resultado zero, PF é o bit 7.", true, "ADD R1, R2, R3"),
        new(Opcode.Sub, "ALU", "SUB Ra, Rb, Rd", "Rd = Ra − Rb. O 9º bit (OF) fica sempre ligado; para comparar use ZF (iguais) e PF (menor, valendo para valores abaixo de 128).", true, "SUB R1, R2, R3"),
        new(Opcode.And, "ALU", "AND Ra, Rb, Rd", "Rd = Ra & Rb, bit a bit.", true, "AND R1, R2, R3"),
        new(Opcode.Or, "ALU", "OR Ra, Rb, Rd", "Rd = Ra | Rb, bit a bit.", true, "OR R1, R2, R3"),
        new(Opcode.Xor, "ALU", "XOR Ra, Rb, Rd", "Rd = Ra ^ Rb, bit a bit.", true, "XOR R1, R2, R3"),
        new(Opcode.Adi, "ALU", "ADI Ra, imm", "Ra = Ra + imm, com imm de 0 a 255. O resultado volta para o próprio Ra.", true, "ADI R1, 10"),
        new(Opcode.Sui, "ALU", "SUI Ra, imm", "Ra = Ra − imm, com imm de 0 a 255. Use no lugar de números negativos.", true, "SUI R1, 1"),
        new(Opcode.Nand, "ALU", "NAND Ra, Rb, Rd", "Rd = inverso de 8 bits de Ra & Rb. O 9º bit fica sempre ligado.", true, "NAND R1, R2, R3"),
        new(Opcode.Nor, "ALU", "NOR Ra, Rb, Rd", "Rd = inverso de 8 bits de Ra | Rb. O 9º bit fica sempre ligado.", true, "NOR R1, R2, R3"),
        new(Opcode.Xnor, "ALU", "XNOR Ra, Rb, Rd", "Rd = inverso de 8 bits de Ra ^ Rb. O 9º bit fica sempre ligado.", true, "XNOR R1, R2, R3"),
        new(Opcode.Str, "Memória", "STR Ra, [m]", "RAM[m] = Ra, com m de 0 a 127 (colchetes obrigatórios). RomMode bloqueia a escrita; RCWCRAM grava 0.", false, "STR R1, [5]"),
        new(Opcode.Lod, "Memória", "LOD Ra, [m]", "Ra = RAM[m], com m de 0 a 127. RCWCRAM faz a leitura devolver 0.", false, "LOD R1, [5]"),
        new(Opcode.In, "Portas", "IN porta, Rd", "Rd = valor da entrada (porta de 1 a 5). A porta vem escrita na instrução, nunca do conteúdo de um registrador.", false, "IN 1, R2"),
        new(Opcode.Out, "Portas", "OUT porta, Rb", "Saída da porta (1 a 6) = Rb. A porta vem escrita na instrução.", false, "OUT 1, R2"),
        new(Opcode.Jmp, "Controle", "JMP alvo", "PC = alvo (rótulo ou número de 0 a 255). Ignorado com o modo IgnoreJMPs.", false, "JMP 0"),
        new(Opcode.Brc, "Controle", "BRC flag, alvo", "Se a flag estiver ativa, PC = alvo. A flag é um número de 1 a 6 ou PF, NF, ZF, NZF, NOF, OF. Só lê as flags guardadas. Ignorado com IgnoreJMPs.", false, "BRC ZF, 0"),
        new(Opcode.Ldi, "Dados", "LDI Ra, imm", "Ra = imm, com imm de 0 a 255.", false, "LDI R1, 127"),
        new(Opcode.Mov, "Dados", "MOV Ra, Rd", "Rd = Ra: copia o valor de um registrador para outro.", false, "MOV R1, R2"),
        new(Opcode.Hlt, "Controle", "HLT", "Para a CPU. O PC fica no HLT e só Reiniciar retoma.", false, "HLT"),
        new(Opcode.Cfg, "Configuração", "CFG imediato", "CFG = imediato de 8 bits: cada bit ligado liga um modo e cada bit desligado desliga o seu, todos de uma vez (o valor substitui o CFG inteiro). Escreva um número (0x41, 0b01000001), nomes ligados por | (ZeroReg|SafeMode) ou 0 para desligar todos.", false, "CFG ZeroReg|SafeMode"),
        new(Opcode.Strx, "Memória", "STRX Rs, [Rj]", "Variante Network (rede): RAM[índice] = Rs. No modo padrão o índice é o último valor escrito em OUT 6 e o campo [Rj] é ignorado.", false, "STRX R2, [R0]", CpuVariant.Network),
        new(Opcode.Lodx, "Memória", "LODX Rd, [Rj]", "Variante Network (rede): Rd = RAM[índice]. No modo padrão o índice é o último valor escrito em OUT 6 e o campo [Rj] é ignorado.", false, "LODX R2, [R0]", CpuVariant.Network),
        new(Opcode.Page, "Extensão", "PAGE imm", "Extensão do simulador (não existe no hardware): o imediato vira o byte alto dos alvos de JMP e BRC seguintes. O montador põe PAGE sozinho quando o programa passa de 256 palavras; com 256 palavras ou menos ele não muda nada.", false, "PAGE 1"),
        new(Opcode.Bank, "Extensão", "BANK imm", "Extensão do simulador (não existe no hardware): escolhe o banco de 256 bytes da RAM para STR, LOD, STRX e LODX. Só tem efeito com RAM maior que 128 bytes (escolha na interface).", false, "BANK 1")
    };

    public static IReadOnlyList<FlagInfo> Flags { get; } = new FlagInfo[]
    {
        new(1, "PF", string.Empty, "Bit 7 do resultado ligado (valores de 128 a 255). Não é \"positivo\" com sinal."),
        new(2, "NF", string.Empty, "Bit 7 ligado e 9º bit desligado."),
        new(3, "ZF", string.Empty, "Resultado igual a zero."),
        new(4, "NZF", "!ZF", "Resultado diferente de zero."),
        new(5, "NOF", "!OF", "9º bit desligado."),
        new(6, "OF", string.Empty, "9º bit ligado (carry). Não é estouro com sinal: 127 + 1 dá OF = 0.")
    };

    public static IReadOnlyList<ModeInfo> Modes { get; } = new ModeInfo[]
    {
        new(0, "ZeroReg", "R0 fica bloqueado: lê 0 e não aceita escrita. Desligado, R0 captura todo resultado escrito nos registradores."),
        new(1, "FlagsLock", "As flags guardadas não mudam mais."),
        new(2, "Debug", "A execução automática pausa; avance só pelo botão Passo."),
        new(3, "RomMode", "A RAM vira só de leitura."),
        new(4, "IgnoreJMPs", "JMP e BRC não desviam."),
        new(5, "RCWCRAM", "Ler a RAM devolve 0 e gravar na RAM grava 0."),
        new(6, "SafeMode", "Em ADD e ADI, se houver carry o resultado satura em 255."),
        new(7, "Bit7", "O bit é guardado, mas ainda não tem função definida.")
    };

    public static IReadOnlyList<(string Title, string Text)> WritingRules { get; } = new (string, string)[]
    {
        ("Comentários", "Tudo depois de ; até o fim da linha é comentário."),
        ("Rótulos", "Escreva nome: no começo da linha e use o nome em JMP e BRC. Pode haver instrução na mesma linha."),
        ("Constantes", ".define NOME valor cria uma constante que vale em qualquer operando numérico."),
        ("Números", "Decimal (10), hexadecimal (0x0A) ou binário (0b0000_1010). Não há números negativos: use SUI no lugar de somar um negativo."),
        ("Separadores", "Os operandos vão separados por vírgula ou por espaço: OUT 1, R2 e OUT 1 R2 são iguais."),
        ("Ordem dos operandos", "Segue a ordem dos campos da instrução: porta ou flag primeiro (OUT 1, R2 · BRC ZF, fim), depois os registradores, com o de escrita por último (ADD R1, R2, R3)."),
        ("CFG", "O CFG é um imediato de 8 bits e cada bit é um modo: o 1 liga e o 0 desliga, todos de uma vez, e o valor substitui o CFG inteiro. CFG 0x41 e CFG ZeroReg|SafeMode são a mesma coisa; CFG 0 desliga todos. Para ligar só mais um modo, repita os que já estavam ligados."),
        ("Registradores", "R0 a R7. Em IN e OUT o registrador também pode ser só o número (OUT 1 2). Com ZeroReg desligado, R0 recebe cópia de todo resultado."),
        ("Memória", "A RAM tem 128 bytes (0 a 127) e o endereço vai entre colchetes: STR R1, [5]. Instrução e dados ficam em memórias separadas."),
        ("Portas", "Entradas IN 1 a 5, saídas OUT 1 a 6. GPU: OUT 2 a 5 são as coordenadas x1, x0, y1, y0, OUT 6 é o comando e IN 1 o retorno. Network: OUT 1 controle, OUT 2 dado, OUT 3 IP, OUT 6 índice; IN 1 usuário, IN 2 rede."),
        ("GPU", GpuCommandCatalog.Guide),
        ("Tamanho", "A memória de programa tem 256 instruções de 16 bits e cresce em páginas de 256 (até 65.536) quando o programa é maior; cada linha de instrução ocupa um endereço (o montador acrescenta PAGE antes dos saltos, quando passa de 256)."),
        ("Erros", "O montador avisa a linha e a coluna do problema e sugere o nome mais parecido quando acha um.")
    };

    /// <summary>Programa pequeno e correto mostrado na referência: conta de 1 a 5 enviando cada valor à saída 1.</summary>
    public const string CompleteExample =
        "; conta de 1 a 5 e envia cada valor para a saída 1\n" +
        ".define LIMITE 5\n" +
        "\n" +
        "    LDI R1, 0           ; contador\n" +
        "    LDI R2, LIMITE\n" +
        "repete:\n" +
        "    ADI R1, 1\n" +
        "    OUT 1, R1\n" +
        "    SUB R2, R1, R3      ; R3 = LIMITE - contador\n" +
        "    BRC NZF, repete     ; repete enquanto o contador não chegou no limite\n" +
        "    HLT";

    /// <summary>Instruções cujo mnemônico, grupo ou descrição contêm o texto (sem diferenciar maiúsculas); vazio devolve todas.</summary>
    public static IEnumerable<InstructionInfo> Search(string query)
    {
        string q = (query ?? string.Empty).Trim();
        if (q.Length == 0)
        {
            return All;
        }

        return All.Where(i =>
            i.Mnemonic.Contains(q, StringComparison.OrdinalIgnoreCase)
            || i.Group.Contains(q, StringComparison.OrdinalIgnoreCase)
            || i.Summary.Contains(q, StringComparison.OrdinalIgnoreCase)
            || i.Syntax.Contains(q, StringComparison.OrdinalIgnoreCase));
    }
}
