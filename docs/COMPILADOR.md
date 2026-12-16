# Compilador de C e Python para a WWPU Mini

Implementado em `src/Wwpu.Compiler` (`net8.0`, depende só de `Wwpu.Core`, **sem Godot**). Entrada: um programa em um subconjunto de **C** ou de **Python**; saída: **texto assembly** da WWPU Mini, que o `Assembler` de sempre monta. Na interface: escolha a linguagem no editor (ou abra um `.c` / `.py`) e aperte **F5**.

## 1. Decisões tomadas (o autor pode mudar qualquer uma)
| Tema | Decisão |
|---|---|
| Linguagens | C e Python, as duas para a mesma AST e o mesmo gerador de código. |
| Tipos | Só `u8` (0 a 255, sem sinal). `int`, `char`, `bool`, `uint8_t` viram `u8` (C avisa sobre `int`). `long`, `float`, ponteiros: erro explicado. Texto entre aspas só existe dentro de `print`, `puts` e `printf` (display de caracteres da GPU). |
| Aritmética | Sempre de 8 bits, como a máquina: `200 + 100` é `44`. Constantes são dobradas com a mesma regra. |
| Variantes | Normal e GPU (portas por `out`/`inp`); Network também usa `STRX`/`LODX` para índice de vetor variável. |
| `CFG` | O compilador **não** liga nenhum modo por conta própria. R0 nunca é usado. `cfg(valor)` escreve o CFG como a instrução (um imediato de 8 bits que **substitui** todos os modos; `cfg(0)` desliga todos; constantes `ZeroReg`, `FlagsLock`, `Debug`, `RomMode`, `IgnoreJMPs`, `RCWCRAM`, `SafeMode`, `Bit7` ligadas por `\|`). Só **ZeroReg, Debug, SafeMode e Bit7** podem ficar ligados: um valor com **FlagsLock, RomMode, IgnoreJMPs ou RCWCRAM** quebraria as flags, a RAM ou os desvios do código gerado, então é **erro de compilação** com o caminho para o assembly (Linguagem → Assembly, ou "Usar como assembly"). Com `SafeMode`, somas, `*` e `<<` constantes não são dobradas (a máquina satura). |
| Mapa de depuração | Sim: `AddressToLine`/`LineToAddress` do resultado são **linhas do código-fonte**; PC destacado e breakpoints funcionam em C e Python. |
| Funções | Expandidas no ponto da chamada (a máquina não tem pilha). Recursão é erro. |

## 2. O que a linguagem aceita
Detalhe e exemplos na janela **F1 → "C e Python"** (`LanguageGuide`, testado).
- **C:** `u8`/`const`/`#define`, vetores fixos, funções, `if/else`, `while`, `do/while`, `for`, `break`, `continue`, `return`, `?:`, `&& || !`, `+ - * / % & | ^ ~ << >>`, comparações, `op=`, `i++`/`i--` como comando. Começa em `main()`.
- **Python:** variáveis, listas fixas (`[1, 2]`, `[0] * 8`, `len`), `def`, `if/elif/else`, `while`, `for i in range(...)` com passo constante, `break`, `continue`, `return`, `pass`, `global`, `and/or/not`, `a if c else b`, comparações encadeadas, `//`, `ord("a")`. O programa são os comandos fora das funções.
- **Funções da máquina:** `inp(porta)`, `out(porta, valor)`, `halt()`, `cfg(valor)`. Porta e valor do `cfg` são constantes.
- **GPU como funções (só na variante GPU; A17):** `print("texto")` (ou `puts("texto")` / `printf("texto")` em C) mostra o texto no display de caracteres (16 posições, ASCII 32..126, cada print troca a linha; `\n` no fim é ignorado). `print(x)`, `printf("%d", x)` e `number(x)` mostram um número no display de número. `pixel(x, y)`, `line(x0, y0, x1, y1)` (Bresenham), `show()` (buffer → tela), `clear()` (tudo), `clear_buffer()` (só o buffer de vídeo, `CSB`) e `read_pixel(x, y)` (0 ou 1, do buffer). Saem como `OUT 2..5` + `OUT 6` com os códigos da tabela de comandos da GPU em uso (`godot/gpu_commands.json`, padrão 1..14 provisórios; um comando que falta na tabela é erro de compilação); os argumentos são calculados todos antes do primeiro `OUT`; o texto sai como `CCB`, um `CHR` por caractere e `MBC`. Fora da GPU é erro com o caminho (use `out`/`inp`). Uma função do programa com o mesmo nome vale no lugar da embutida. Para mostrar um número, a expressão é calculada duas vezes (nibble alto e baixo): não pode ter chamada (`inp()`); guarde antes numa variável.

## 3. Como o código sai (o que dá para ler em "Ver assembly gerado")
- **Registradores:** R1..Rk são temporários (pilha de expressão); as variáveis escalares mais usadas (peso = acessos × 10^profundidade de laço) ocupam R7 para baixo. O resto vai para a RAM (128 bytes). A primeira passada mede quantos temporários o programa pede; a segunda usa todos os registradores que sobram.
- **Comparações sem "borrow":** como o 9º bit de `SUB` é sempre 1, usa-se o **carry de `ADD`**: `a > b` é o carry (`OF`) de `a + ~b` (com `~b = NAND b, b`). Isso dá `NAND; ADD; BRC OF` (3 instruções), e com constante `ADI x, 255 - c; BRC OF`. `<`, `<=`, `>=` vêm trocando os lados e escolhendo `OF` ou `NOF`. Igualdade é `SUB` + `ZF`. Conferido nos 65.536 pares (`CarryComparisonTests`).
- **Flags:** `x == 0`, `if (x)` usam `ADI x, 0`, omitido quando a instrução anterior já deixou as flags daquele registrador.
- **`*`, `/`, `%`:** laços (por constante pequena, somas ou dobros). `x % 2^k` vira `AND`. Divisor zero em tempo de execução: `/` dá 255 e `%` devolve o dividendo; divisor constante zero é erro de compilação. `>>` é divisão por `2^n`; `<<` e `>>` só com quantidade constante.
- **Vetores:** índice constante é um endereço fixo. Índice variável: na variante Normal/GPU, uma cadeia `SUI/BRC/LOD` (4 instruções por elemento; um índice fora do vetor cai no último elemento); na Network, `OUT 6` + `STRX`/`LODX`.
- **Curto-circuito** em `&&`, `||` e no `?:`; `&&`, `||`, `!` e comparações valem 0 ou 1.
- **Python `range(a, b, passo)`** com |passo| ≥ 2 sai do laço quando falta menos de um passo para o fim (o contador de 8 bits não dá a volta).

## 4. Limites que o usuário vai encontrar
Na variante Network, um índice fora do vetor acessa outra posição da RAM (o endereço é mascarado com `RAM − 1`: `0x7F` com os 128 bytes padrão), então confira os limites. Breakpoints: um clique marca só o primeiro endereço da linha (numa função expandida em dois lugares, só a primeira cópia para). Sem limite de instruções (passando de 256, o montador põe `PAGE` sozinho); 128 bytes de RAM por padrão (o seletor **RAM** da barra de cima oferece 256 B, 1 KB, 4 KB e 64 KB); sem recursão; sem strings; vetores de índice variável são caros na variante Normal; expressões que pedem mais de 7 registradores dão erro ("divida em partes").

## 5. Estrutura e testes
- `Lexer` (C e Python), `ParserBase` + `CParser` + `PyParser` → AST (`Ast.cs`) → `Resolver` (nomes, constantes, recursão, tamanhos de vetor, dobra) → `CodeGen` → `SourceCompiler.Compile` (texto) → `ProgramBuilder.Build` (palavras montadas com linhas do código-fonte) → `SimulatorHost.LoadAssembled`.
- Testes (`tests/Wwpu.Tests/Compiler*.cs`, `CarryComparisonTests`, `ProgramBuilderTests`, `LanguageGuideTests`): **diferencial** com expressões aleatórias e com programas aleatórios (if, laços, break/continue, função inline) contra um interpretador em C#, em C e em Python; recursos da linguagem; mensagens de erro com linha e coluna; exemplos `examples/09_fibonacci.c`, `10_primos.py`, `11_ordenacao.c`.
- Interface: `scripts/ui_smoke.gd` cobre troca de linguagem, F5 compila, assembly gerado, erro com linha/coluna, breakpoint por linha do C e abrir `.py`.

## 6. Ideias que ficam para depois (peça o aval)
Inteiros de 16 bits; vetores passados a funções; `switch`; sub-rotinas compartilhadas (um único corpo para funções chamadas muitas vezes, com retorno por despacho) para economizar instruções; propagação de constantes mais forte; compilar para a V1 quando existir.

## RAM maior e programas sem limite (14/12/2026, decisões A14 e A15)
- **Programa:** não há mais o limite de 256 instruções. Passando de 256, o **montador** (não o compilador) põe um `PAGE` antes de cada `JMP`/`BRC`; o código gerado não muda. Até 256 tudo sai idêntico.
- **RAM:** `SourceCompiler.Compile(..., ramSize)` e `ProgramBuilder.Build(..., ramSize)` recebem o tamanho escolhido (128 padrão; 256, 1024, 4096, 65536). Com mais de 256 bytes, variáveis acima do endereço 255 são acessadas com `BANK b` antes e `BANK 0` depois (o resto do programa sempre supõe o banco 0), e cada vetor é alinhado para ficar **inteiro** dentro de um banco de 256 bytes (um vetor tem até 255 elementos, porque as constantes são de 8 bits). Na Network o índice variável usa `ADI` (byte baixo da base) + `BANK` + `OUT 6` + `STRX`/`LODX`.
- **Custo:** um acesso a variável em banco alto gasta 2 instruções a mais; prefira deixar as variáveis mais usadas no começo (banco 0) ou em registradores.
