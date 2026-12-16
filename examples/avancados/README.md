# Programas avançados

Nove programas maiores, que só cabem porque a memória de programa não tem limite e a RAM pode ser escolhida (seletor **RAM**, barra de cima). Cada um é conferido por `tests/Wwpu.Tests/AdvancedExamplesTests.cs`. O guia de C e Python é `docs/TUTORIAL_C_PYTHON.md`.

| Arquivo | Variante | RAM | Resultado |
|---|---|---|---|
| `crc32.c` | qualquer | 128 B | CRC-32 de `123456789` = `CB F4 39 26` (OUT 1) |
| `sha1.c` | Network | 128 B | SHA-1 de `abc` = `A9 99 3E 36 47 06 81 6A BA 3E 25 71 78 50 C2 6C 9C D0 D8 9D` (OUT 1, 20 bytes) |
| `sha256.c` | Network | **1 KB ou mais** | SHA-256 de `abc` = `BA 78 16 BF 8F 01 CF EA 41 41 40 DE 5D AE 22 23 B0 03 61 A3 96 17 7A 9C B4 10 FF 61 F2 00 15 AD` (OUT 1, 32 bytes) |
| `teste_network.c` | Network | 128 B | OUT 4 = 0 (autoteste), OUT 5 = 224 (soma); eco de rede por IN 2 e relatório por IN 1 |
| `teste_teclado.asm` | GPU | 128 B | cada tecla acende uma lâmpada |
| `tron.py` | GPU | 128 B | Tron: W A S D viram a cobra, T ou Y recomeça |
| `jogo_da_velha.c` | GPU | 128 B | Jogo da Velha para dois: W A S D movem o cursor, T joga, Y recomeça; `print` diz a vez e o resultado, `pixel` desenha o tabuleiro e o placar vai no display de número |
| `cobrinha.c` | GPU | 128 B | Jogo da Cobrinha: W A S D viram, a cobra come a lâmpada que pisca e cresce (3 a 16 pedaços), T/Y recomeça. `print` mostra "Fim de jogo" ou "Voce venceu!", `pixel` desenha, o display de número conta os pontos. Use o clock máximo (2000 Hz, ~7 quadros por segundo) |
| `contador_0_255.c` | GPU | 128 B | `number(i)` conta de 0 a 255 no display de número (~16.000 ciclos) e termina com `puts("Chegou em 255")` |

## Como rodar

1. Escolha a **Variante** e, para o SHA-256, **RAM: 1 KB** (com 128 B o compilador recusa o programa e diz para escolher mais RAM).
2. **Abrir...** o arquivo. Os que terminam (`crc32`, `sha1`, `sha256`) rodam com **Até HLT/BP**; o SHA-256 precisa de ~5 milhões de ciclos.
3. Os de teclado (`teste_teclado.asm`, `tron.py`): marque **Teclado → IN 2**, clique fora do editor e use o clock de ~200–1000 Hz.
4. O de Network: digite bytes no campo `IN 2` da aba Portas (cada byte é confirmado com `OUT 1 = 255`; o byte 250 fecha a mensagem) ou ponha qualquer valor em `IN 1` para pedir o relatório.

O SHA-1 e o SHA-256 fazem as contas de 32 bits byte a byte (somas com vai-um, rotações, XOR) e mostram o limite prático da máquina: são centenas de milhares (SHA-1) ou milhões (SHA-256) de ciclos para um bloco só.
