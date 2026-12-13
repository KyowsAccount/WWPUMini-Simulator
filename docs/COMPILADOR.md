# Compilador para a WWPU Mini — projeto (ainda não implementado)

Este documento prepara o compilador que o autor pretende fazer depois: **linguagem de programação "de verdade" → assembly da WWPU Mini**. Nada aqui está implementado. O que existe hoje e vai servir de base está na seção 4; as decisões que dependem do autor estão na seção 7.

## 1. O que o alvo oferece e o que ele NÃO oferece

Regras da máquina que o compilador precisa respeitar (todas conferidas no simulador, ver `SPEC.md`):

| Tema | Fato | Consequência para o compilador |
|---|---|---|
| Registradores | R0–R7, 8 bits. Com `ZeroReg` desligado, **R0 copia todo resultado escrito**; ligado, R0 vale 0 e não muda | Começar o programa com `CFG ZeroReg, 1`: R0 vira o zero constante e sobram R1–R7 para alocar |
| Pilha e chamadas | Não há `CALL`/`RET` nem pilha | Sem recursão. Funções viram *inline* (ou sub-rotinas com um registrador/RAM de "endereço de retorno" e uma cadeia de `BRC`) |
| Memória de dados | 128 bytes; o endereço é **imediato de 7 bits** na instrução (`STR Ra, [m]`) | Variáveis são globais em endereços fixos; sem heap, sem ponteiros. Só na variante Network há índice em tempo de execução (`OUT 6, Rj` + `STRX`/`LODX`) |
| Programa | Até 256 instruções de 16 bits; `JMP`/`BRC` com alvo absoluto de 8 bits | O compilador precisa contar instruções e falhar com mensagem clara ao passar de 256 |
| Imediatos | `LDI`, `ADI`, `SUI`: 0 a 255, sem negativos | Subtrair constante é `SUI`; constante negativa vira o complemento de 8 bits |
| ALU | `ADD ADI SUB SUI AND OR XOR NAND NOR XNOR`. **Não há** deslocamento, multiplicação nem divisão | Deslocar à esquerda = `ADD x, x`; o resto vira rotina (laços de soma/subtração) |
| Flags | Só a ALU as atualiza; `BRC` só lê. `OF` = 9º bit (carry real só em `ADD`/`ADI`); em `SUB`/`SUI`/`NAND`/`NOR`/`XNOR` o 9º bit é **sempre 1** | **Não existe "borrow"**: comparar com `SUB` + `OF` não funciona (seção 3) |
| Portas | `IN porta, Rd` / `OUT porta, Rb`: a porta é escrita na instrução | Número de porta é constante em tempo de compilação |
| Modos | `SafeMode` satura `ADD`/`ADI` em 255; `RomMode`, `RCWCRAM`, `IgnoreJMPs`, `FlagsLock` mudam o comportamento | O compilador não deve ligá-los sem o programador pedir |

## 2. Linguagem de origem (sugestão)

Um subconjunto pequeno de C, para não esconder as limitações da máquina:

- Tipo único `u8` (0 a 255); constantes `const`; variáveis globais (cada uma ganha um endereço de RAM).
- `if`/`else`, `while`, `for` com limites constantes, `break`/`continue`.
- Expressões `+ - & | ^ ~ == != < <= > >=`; `<<` e `>>` por constante; `*`, `/`, `%` viram rotinas.
- Entrada e saída explícitas: `in(porta)`, `out(porta, valor)`, `halt()`.
- Funções sem recursão, expandidas no ponto da chamada.
- Vetores com índice constante (variante Normal/GPU) ou com índice em tempo de execução (variante Network).

Fora do escopo da primeira versão: `u16`, inteiros com sinal, ponteiros, strings.

## 3. Comparar bytes de 0 a 255 sem "borrow"

Como o 9º bit do `SUB` é sempre 1, só o bit 7 (`PF`) distingue "menor". `PF` sozinho só vale para operandos abaixo de 128. A técnica proposta compara em duas etapas (R1 = a, R2 = b, R0 = zero com `ZeroReg`):

```
    CFG ZeroReg, 1
    XOR R1, R2, R3       ; PF = bit 7 de a ^ b: os bits mais altos são diferentes?
    BRC PF, difere
    SUB R1, R2, R3       ; mesmo bit 7: |a - b| < 128, então PF = 1 só quando a < b
    BRC PF, menor
    JMP nao_menor
difere:
    ADD R1, R0, R3       ; copia a e deixa PF = bit 7 de a
    BRC PF, nao_menor    ; a >= 128 e b < 128: a > b
menor:                   ; a < 128 e b >= 128: a < b
    ...
```

Validada por teste exaustivo nos 65.536 pares (`tests/Wwpu.Tests/ComparisonTechniqueTests.cs`). Igualdade é `SUB` + `ZF`.

Aritmética de 16 bits (futura): `ADD` nos bytes baixos; o carry real vem em `OF` (`BRC OF`); soma-se 1 ao byte alto com `ADI`.

## 4. O que já existe e o compilador reaproveita

- `Assembler.Assemble(texto, variante)` → `AssemblyResult`: `Words`, `Labels`, `Defines`, `AddressToLine`, `LineToAddress`, `Errors`/`Warnings` (`AssemblyDiagnostic` com linha, coluna e sugestão). O compilador gera **texto assembly** e deixa o montador codificar e validar: qualquer erro de limite (256 instruções, RAM, imediato) já sai com linha.
- `InstructionCatalog.All`: tabela legível por máquina do ISA (opcode, sintaxe, flags, variante). Serve para o gerador de código conferir o que pode emitir.
- `Isa` (codificação), `WwpuCpu` (execução determinística) e `SimulatorHost` (sessão): permitem testar o código gerado sem interface.
- Convenções de teste do projeto: xUnit no núcleo; programas de exemplo em `examples/` com teste que os executa.

## 5. Arquitetura proposta

Novo projeto `src/Wwpu.Compiler` (`net8.0`, depende só de `Wwpu.Core`, **sem Godot**) e `tests/Wwpu.Compiler.Tests`:

1. **Léxico e sintaxe** → AST, com erros `linha:coluna` no mesmo formato do montador.
2. **Verificação**: nomes, tipos `u8`, faixas de constantes, ausência de recursão, limites (RAM 128, programa 256).
3. **IR de três endereços** com registradores virtuais; dobra de constantes e remoção de código morto.
4. **Alocação** R1–R7 (varredura linear); o que não couber vai para posições fixas de RAM.
5. **Geração** de texto assembly, com comentários apontando a linha de origem, e um mapa linha-fonte ↔ linha-assembly.
6. Entrega do texto ao `Assembler`; as palavras resultantes vão para `SimulatorHost.AssembleAndLoad` como hoje.

Integração com o simulador (quando o compilador existir): define-se então uma abstração `ISourceCompiler` no núcleo (não agora, para não fixar uma API errada); a UI ganha um botão "Compilar" que coloca o assembly gerado no editor e carrega; os erros do compilador entram na mesma lista de problemas.

## 6. Plano em etapas (cada uma com sua verificação)

1. **Subconjunto mínimo**: `u8`, `+ - & | ^`, atribuição, `if`/`else`, `while`, `in`/`out`/`halt`. Verificação: testes "programa-fonte → saídas esperadas" rodando o código gerado em `WwpuCpu`.
2. **Comparações completas** (seção 3) e `for`.
3. **Funções inline** e vetores de índice constante.
4. **Deslocamento, multiplicação, divisão e resto** como rotinas.
5. **16 bits** (soma, subtração, comparação).
6. **Variante Network**: vetores com índice dinâmico via `OUT 6` e `STRX`/`LODX`.
7. **Otimizações** para caber em 256 instruções.

Teste de confiança em todas as etapas: um **interpretador da linguagem-fonte** comparado com a execução do código compilado em programas aleatórios (teste diferencial).

## 7. Decisões que dependem do autor

- Nome e sintaxe da linguagem; subconjunto de C está bom?
- `u8` apenas, ou também inteiros com sinal (a WWPU tem visão "com sinal" só na interface)?
- Quais variantes o compilador mira primeiro (Normal, GPU, Network)?
- Convenção `ZeroReg` ligado no início de todo programa gerado (recomendado) ou programas que usam R0 livremente?
- Saída de depuração: o mapa linha-fonte ↔ endereço deve alimentar breakpoints no código-fonte?
