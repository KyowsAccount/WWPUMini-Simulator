# Programando a WWPU Mini em C e Python (guia rápido)

Tudo abaixo foi **executado no simulador** (os resultados escritos são os que saíram de lá), em C e em Python.

## Como rodar
1. Escolha a **Variante** (Normal, GPU ou Network) e depois **Abrir...** o arquivo (`.c`, `.py` ou `.asm`), ou escolha a **Linguagem** no editor e cole o código.
2. **F5** compila e carrega. Erros aparecem na lista, com linha e coluna.
3. **Até HLT/BP** roda tudo na hora; **Executar** roda no ritmo do clock; **Passo (F10)** vai uma instrução por vez.
4. **Ver assembly gerado** mostra o que o compilador fez.
5. Saídas e entradas: aba **Portas** (OUT 1–6 e IN 1–5). Digite o valor de uma entrada no campo `IN n` e dê Enter.

## A regra mais importante: só existe um tipo
Todo número é de 8 bits sem sinal (0 a 255) e as contas dão a volta: `200 + 100` vale 44, `100 - 200` vale 156 (256 − 100).
`int`, `char` e `bool` viram `u8`. Não há `float`, `long`, ponteiros, strings, recursão nem `printf`.

## As quatro funções da máquina
| Função | O que faz |
|---|---|
| `out(porta, valor)` | escreve em OUT 1..6 (a **porta é um número fixo**, o valor pode ser variável) |
| `inp(porta)` | lê IN 1..5 |
| `halt()` | para a CPU (`HLT`) |
| `cfg(valor)` | escreve o CFG (modos como `SafeMode`, `ZeroReg`, `Debug`) |

Portas: Normal usa OUT 1 como saída livre. **GPU**: OUT 2..6 são da tela (x1, x0, y1, y0 e comando), `inp(1)` devolve `PXD`. **Network**: OUT 1 = controle (255 limpa IN 1 e IN 2), OUT 2 = dado, OUT 3 = IP, OUT 6 = índice da RAM indireta; IN 1 = usuário, IN 2 = rede. **Teclado** (opção "Teclado → IN 2"): W A S D T Y J K = bits 0 a 7 de IN 2.

## 1. A primeira saída
```c
void main() {
    out(1, 42);                  // escreve 42 na saída OUT 1
}
```
```python
out(1, 42)                       # escreve 42 na saída OUT 1
```
Resultado: `OUT 1 = 42`.

## 2. Contas (e a volta dos 8 bits)
```c
void main() {
    u8 a = 200;
    u8 b = 100;
    out(1, a + b);               // 44
    out(2, b - a);               // 156
    out(3, a / 7);               // 28
    out(4, a % 7);               // 4
}
```
```python
a = 200
b = 100
out(1, a + b)                    # 44
out(2, b - a)                    # 156
out(3, a // 7)                   # 28  (em Python a divisão é //)
out(4, a % 7)                    # 4
```
Resultado: `44, 156, 28, 4`.

## 3. if, for e while
```c
void main() {
    u8 soma = 0;
    u8 i;
    for (i = 1; i <= 10; i++) { soma += i; }
    out(1, soma);                // 55
    u8 n = 5;
    u8 fat = 1;
    while (n > 1) { fat *= n; n--; }
    out(2, fat);                 // 120
    if (soma > fat) { out(3, 1); } else { out(3, 2); }   // 55 não é maior que 120: sai 2
}
```
```python
soma = 0
for i in range(1, 11):           # 1..10 (o 11 não entra)
    soma += i
out(1, soma)                     # 55
n = 5
fat = 1
while n > 1:
    fat *= n
    n -= 1
out(2, fat)                      # 120
if soma > fat:
    out(3, 1)
else:
    out(3, 2)
```
Resultado: `55, 120, 2`.

## 4. Funções e vetores
```c
u8 dobro(u8 x) { return x + x; }
void main() {
    u8 v[4] = {5, 10, 15, 20};
    u8 i;
    u8 total = 0;
    for (i = 0; i < 4; i++) { total += dobro(v[i]); }
    out(1, total);               // 100
    v[2] = 99;
    out(2, v[2]);                // 99
}
```
```python
def dobro(x):
    return x + x
v = [5, 10, 15, 20]
total = 0
for i in range(4):
    total += dobro(v[i])
out(1, total)                    # 100
v[2] = 99
out(2, v[2])                     # 99
```
Resultado: `100, 99`. Cada chamada de função é **copiada no lugar** (a máquina não tem pilha): muitas chamadas deixam o programa grande (sem problema: a memória de programa não tem mais limite).

## 5. Entrada e parada
```c
void main() {
    u8 x = inp(1);               // IN 1 = 21
    out(1, x + x);               // 42
    while (inp(2) == 0) { }      // espera IN 2 ficar diferente de zero
    out(2, 1);
    halt();
}
```
```python
x = inp(1)
out(1, x + x)
while inp(2) == 0:
    pass
out(2, 1)
halt()
```
Com `IN 1 = 21` e `IN 2 = 1`: `OUT 1 = 42`, `OUT 2 = 1`, e a CPU para.

## 6. CFG: somar sem dar a volta
```c
void main() {
    u8 a = 200;
    u8 b = 100;
    out(1, a + b);               // 44
    cfg(SafeMode);               // liga o SafeMode (o valor substitui o CFG inteiro)
    out(2, a + b);               // 255: satura em vez de dar a volta
}
```
Em Python é igual, sem `;`. Resultado: `44, 255`. (Modos como `RomMode` só valem em assembly.)

## 7. A tela de lâmpadas (variante GPU)
```c
void main() {
    out(3, 5);  out(5, 3);       // x0 = 5, y0 = 3
    out(6, 14);                  // comando 14 = PND: liga o pixel (x0, y0) no buffer
    out(2, 12); out(4, 10);      // x1 = 12, y1 = 10
    out(6, 1);                   // comando 1 = DRW: linha de (x0, y0) até (x1, y1)
    out(6, 4);                   // comando 4 = MBS: mostra o buffer na tela
}
```
Resultado: uma diagonal de (5,3) até (12,10). Outros comandos: 7 = CSB (limpa o buffer), 11 = PXD (lê o pixel, resposta em `inp(1)`).

## 9. Hello, World! e desenho na GPU (variante GPU)
Escolha **Variante → GPU** antes de abrir o arquivo. `print("Hello, World!")` aparece no **display de caracteres** (16 posições, só ASCII; cada `print` troca a linha). Em C use `puts("texto")` ou `printf("texto")`.
```python
print("Hello, World!")
line(0, 0, 15, 15)       # linha de Bresenham no buffer de vídeo
pixel(15, 0)             # um ponto no buffer
show()                   # o buffer passa para a tela de lâmpadas
print(42)                # um número: display de número (sem buffer)
```
Funções: `print(x)`/`number(x)`/`printf("%d", x)` (número), `pixel(x, y)`, `line(x0, y0, x1, y1)`, `show()`, `clear()` (limpa tudo), `clear_buffer()` (limpa só o desenho; a tela fica até o próximo `show()`) e `read_pixel(x, y)` (1 se o ponto do buffer está aceso). Coordenadas vão de 0 a 15. Exemplos prontos: `examples/demos/08_ola_mundo.py` e `09_escada.c`.

## Pegadinhas que já me morderam
- **`OUT 2..6` na GPU são da tela**: não use como saída de dados (só o `OUT 1` é livre).
- **Descer com `u8`**: `for (i = 15; i >= 0; i--)` nunca termina (0 − 1 = 255). Use `for (i = 15; i < 16; i--)` ou conte com `ZF`.
- **Subtrair não "estoura"**: `SUB`/`SUI` deixam a flag OF sempre ligada, então laços terminam por `== 0`, não por "passou de zero".
- **Comparar é sem sinal**: `3 - 5` vale 254, então `3 - 5 < 0` nunca é verdade.
- **Deslocamento só por constante**: `x << 3` vale; `x << n` com `n` variável não.
- **Vetor com índice variável é caro** (4 instruções por elemento) na Normal e GPU; na **Network** custa só 2 (usa `STRX`/`LODX`).
- **Limites**: sem limite de instruções (passando de 256, o montador põe um `PAGE` antes de cada salto sozinho) e **128 bytes de RAM por padrão**. Precisa de mais? Escolha no seletor **RAM** (256 B, 1 KB, 4 KB ou 64 KB); o programa é montado de novo na hora. Um vetor tem no máximo 255 elementos.

## Programas grandes: `examples/avancados`
Com a memória de programa sem limite e a RAM escolhida no seletor, cabem programas de verdade. Todos rodam e são conferidos por testes automáticos:

| Arquivo | Variante | RAM | O que faz |
|---|---|---|---|
| `crc32.c` | qualquer | 128 B | CRC-32 de `123456789`: `CB F4 39 26` em `OUT 1` |
| `sha1.c` | Network | 128 B | SHA-1 de `abc`: `A9 99 3E 36 ...` (20 bytes em `OUT 1`; 3 páginas de programa) |
| `sha256.c` | Network | **1 KB** | SHA-256 de `abc`: `BA 78 16 BF ...` (32 bytes em `OUT 1`; ~5.100 palavras, 5 milhões de ciclos: use **Até HLT/BP**) |
| `teste_network.c` | Network | 128 B | autoteste da RAM indireta, eco de rede e relatório |
| `teste_teclado.asm` | GPU | 128 B | cada tecla (W A S D T Y J K) acende uma lâmpada |
| `tron.py` | GPU | 128 B | Tron com o teclado (W A S D, T/Y recomeça) |
| `jogo_da_velha.c` | GPU | 128 B | Jogo da Velha para dois (W A S D, T joga, Y recomeça) com `print`, `pixel` e `number` |
| `cobrinha.c` | GPU | 128 B | Jogo da Cobrinha (W A S D, T/Y recomeça) com `print`, `pixel` e `clear_buffer` |
| `contador_0_255.c` | GPU | 128 B | Contador de 0 a 255 no display de número com `number(i)` |

O `sha256.c` guarda a tabela K (64 constantes de 32 bits = 256 bytes) na RAM, por isso **não compila com 128 B**: o erro pede mais RAM no seletor. Com mais de 256 bytes, o compilador usa `BANK` sozinho (e volta ao banco 0), e cada vetor fica inteiro dentro de um banco.
