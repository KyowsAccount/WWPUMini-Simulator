# Demos para ver a WWPU Mini trabalhando

Nove programas para a **tela de lâmpadas 16 × 16** e os displays da GPU 4BAGP: três em assembly, três em C e três em Python.
Cada um é conferido por testes automáticos (`DemosTests`), contra um modelo independente.

## Como rodar qualquer uma

1. Em **Variante**, escolha **GPU** (antes de abrir o arquivo).
2. **Abrir...** (ou arraste o arquivo para a janela). O editor troca a linguagem sozinho (`.asm`, `.c`, `.py`) e o programa já é montado ou compilado.
3. **Executar (Espaço)**. O clock padrão (0,14 Hz) é lento demais para animação: arraste o slider para a faixa da tabela.
4. Quer ver o resultado final na hora? Use **Até HLT/BP** (as demos que terminam) e olhe a tela.

Dica: **Tela cheia (F11)** deixa a tela de lâmpadas bem maior, e **Ver assembly gerado** mostra o que o compilador fez com o C e o Python.

| # | Arquivo | Linguagem | Termina? | Clock bom | O que você vê |
|---|---|---|---|---|---|
| 01 | `01_sierpinski.asm` | Assembly | sim (1.543 ciclos) | 200–2000 Hz | O triângulo de Sierpinski surge linha por linha. Pixel aceso quando `x AND y == 0`: 81 pixels, 18 instruções |
| 02 | `02_bolinha_quicando.asm` | Assembly | não | ~600 Hz | Uma bolinha quica pela tela na diagonal. `OUT 1` conta as batidas nas paredes |
| 03 | `03_espiral.asm` | Assembly | sim (5.579 ciclos) | ~1000 Hz | Uma espiral dupla se desenha sozinha e termina no centro (`HLT`). Vira à direita ao achar a borda ou um braço (consulta `PXD`) |
| 04 | `04_crivo.c` | C | sim (40.209 ciclos) | 2000 Hz ou **Até HLT** | Crivo de Eratóstenes: pixel `n` = número `n`. Acende os múltiplos de cada primo; os apagados que sobram (menos 0 e 1) são os primos. `OUT 1` = **54** |
| 05 | `05_pong.c` | C | não | 2000 Hz | Pong que joga sozinho: duas raquetes seguem a bola e cada uma erra de propósito a cada 4ª defesa. Placar em `OUT 1` (hexadecimal: 1º dígito esquerda, 2º direita) |
| 06 | `06_regra30.py` | Python | sim (34.792 ciclos) | 2000 Hz ou **Até HLT** | Autômato celular Regra 30 de Wolfram: uma célula no meio e o caos aparece linha a linha, tudo com operações bit a bit em 2 bytes |
| 07 | `07_helice.py` | Python | não | ~1000 Hz | Uma hélice (duas linhas em cruz) gira sem parar. `OUT 1` conta os quartos de volta |
| 08 | `08_ola_mundo.py` | Python | sim | **Até HLT/BP** | `print("Hello, World!")` aparece no display de caracteres; `line()` desenha a moldura e as diagonais e `show()` as põe na tela; o display de número termina em 49 (`print(i * i)`) |
| 09 | `09_escada.c` | C | sim | **Até HLT/BP** | `puts("Escada")`, uma escada de lâmpadas com `pixel()` + `show()` e a contagem das acesas com `read_pixel()`: 31 no display de número |

## Para mexer e ver o que acontece

- **01:** troque `AND R1, R2, R3` por `OR` ou `XOR` e rode de novo (outro desenho).
- **02:** mude os valores iniciais de `R1`..`R4` (posição e direção; `255` é `-1`).
- **04:** o laço `for (p = 2; p <= 15; p++)` para em 15 porque `16 * 16` não cabe em 8 bits: é o limite da máquina.
- **05:** em `el = ((nl & 3) == 0) ? 4 : 1;` troque o `3` por `1` (errar a cada 2ª defesa) ou por `7` (a cada 8ª).
- **06:** troque `esq_lo ^ (lo | dir_lo)` e `esq_hi ^ (hi | dir_hi)` por `esq_lo ^ dir_lo` (Regra 90: volta o triângulo de Sierpinski).
- **07:** `pa(15 - y, x)` é a segunda linha, girada 90 graus; comente essa chamada e sobra um ponteiro só.

## Limites que aparecem nas demos

Ver `docs/COMPILADOR.md`: só inteiros de 8 bits (por isso o crivo para em 15: `16 * 16 = 256` não cabe), e sem recursão. O programa não tem mais limite de instruções (o Pong em C usa 220), mas passando de 256 o montador põe um `PAGE` antes de cada salto.
