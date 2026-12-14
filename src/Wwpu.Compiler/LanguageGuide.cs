using System.Collections.Generic;

namespace Wwpu.Compiler;

/// <summary>
/// Texto da aba "C e Python" da janela de instruções. Os exemplos são compilados e executados nos testes,
/// então o guia não pode prometer o que o compilador não faz.
/// </summary>
public static class LanguageGuide
{
    public const string CExample = """
        // Soma de 1 até n, e um aviso quando a entrada 1 passa de 10
        u8 soma(u8 n) {
            u8 total = 0;
            u8 i;
            for (i = 1; i <= n; i++) {
                total += i;
            }
            return total;
        }

        void main() {
            out(1, soma(5));     // saída 1 = 15
            u8 x = inp(1);       // lê a entrada 1
            if (x > 10) {
                out(2, 1);
            }
        }
        """;

    public const string PythonExample = """
        # Soma de 1 até n, e um aviso quando a entrada 1 passa de 10
        def soma(n):
            total = 0
            for i in range(1, n + 1):
                total += i
            return total

        out(1, soma(5))          # saída 1 = 15
        x = inp(1)               # lê a entrada 1
        if x > 10:
            out(2, 1)
        """;

    public static IReadOnlyList<(string Title, string Text)> Topics { get; } = new (string, string)[]
    {
        ("Como usar",
            "Escolha C ou Python em \"Linguagem\" (ou abra um arquivo .c ou .py) e aperte F5. O compilador gera o assembly da WWPU Mini, monta e carrega. " +
            "\"Ver assembly gerado\" mostra o resultado. Erros aparecem na lista com linha e coluna do seu código; a linha em execução e os breakpoints também são as do seu código."),
        ("Só existe um tipo",
            "Todo valor é um inteiro de 8 bits sem sinal (0 a 255), como a máquina. As contas dão a volta: 200 + 100 vale 44 e 3 - 5 vale 254. " +
            "Por isso int, char, bool e uint8_t (C) viram o mesmo tipo, u8; long, float e ponteiros não existem. Números negativos escritos no código viram 256 - n."),
        ("Funções da máquina",
            "inp(porta) lê a entrada IN 1 a 5. out(porta, valor) escreve na saída OUT 1 a 6. halt() para a CPU. cfg(valor) escreve o CFG: um valor de 8 bits em que cada bit liga um modo e o resto desliga, tudo de uma vez (como a instrução CFG). Use as constantes ZeroReg, FlagsLock, Debug, RomMode, IgnoreJMPs, RCWCRAM, SafeMode e Bit7 ligadas por |: cfg(ZeroReg | SafeMode), cfg(0) desliga todos. Só ZeroReg, Debug, SafeMode e Bit7 podem ficar ligados: FlagsLock, RomMode, IgnoreJMPs e RCWCRAM quebrariam as comparações, a RAM ou os desvios que o compilador gera, então para usá-los escreva em assembly (o CFG funciona normalmente lá). " +
            "A porta e o valor do cfg são números escritos no código (constantes ou contas com constantes), nunca variáveis, porque a instrução os carrega."),
        ("A GPU em C e Python (variante GPU)",
            "print(\"Hello, World!\") mostra o texto no display de caracteres (16 posições, ASCII de 32 a 126; cada print troca a linha). Em C: puts(\"texto\") e printf(\"texto\"). " +
            "print(x) ou printf(\"%d\", x) ou number(x) mostram um número no display de número. Na tela de lâmpadas 16 × 16: pixel(x, y) liga um ponto, line(x0, y0, x1, y1) desenha uma linha (Bresenham), " +
            "show() puxa o desenho para a tela, clear() limpa tudo, clear_buffer() limpa só o desenho (a tela fica até o próximo show(): é assim que se anima sem piscar) e read_pixel(x, y) devolve 1 se o ponto do desenho está aceso. Pixel e linha só aparecem na tela depois de show(). " +
            "Valem só na variante GPU (nas outras use out e inp). Uma função sua com o mesmo nome continua valendo no lugar da embutida."),
        ("O que cabe em C",
            "Variáveis globais e locais u8, const e #define, vetores de tamanho fixo (u8 v[4] = {1, 2, 3, 4};), funções, if/else, while, do/while, for, break, continue, return, " +
            "a ? b : c, && || !, + - * / % & | ^ ~ << >>, comparações, atribuições compostas (+= -= *= ...) e i++ / i-- como comando. O programa começa em main()."),
        ("O que cabe em Python",
            "Variáveis, listas de tamanho fixo (v = [1, 2, 3] ou v = [0] * 8, com len(v)), def, if/elif/else, while, for i in range(...) com passo constante, break, continue, return, pass, " +
            "global, and/or/not, a if c else b, + - * // % & | ^ ~ << >>, comparações encadeadas (0 < x < 10). O programa são os comandos fora das funções. Não há strings (só dentro de print), import, classes nem listas que crescem. print só vale na variante GPU; nas outras use out()."),
        ("Limites da máquina",
            "Sem recursão (não há pilha): cada chamada de função é copiada no lugar. O programa não tem limite de instruções (a memória de programa cresce, até 65.536 palavras; o montador põe os PAGE dos saltos sozinho) e a RAM tem 128 bytes por padrão (escolha 256 B, 1 KB, 4 KB ou 64 KB no seletor de RAM; um vetor tem até 255 elementos e fica dentro de um banco de 256 bytes). " +
            "Multiplicação, divisão e resto viram laços (dividir por zero dá 255 e o resto devolve o dividendo). Deslocamentos precisam de quantidade constante. " +
            "Vetor com índice variável vira uma cadeia de comparações (4 instruções por elemento) ou, na variante Network, STRX/LODX."),
        ("Diferenças para C e Python de verdade",
            "As contas são sempre de 8 bits. Em Python, range(a, b) deixa a variável em b no fim (e não em b - 1) e b precisa caber em 8 bits. " +
            "&& e || (and e or) devolvem 0 ou 1. Funções só devolvem u8; em C, ponteiros, structs e strings não existem (puts e printf só aceitam texto fixo ou \"%d\").")
    };
}
