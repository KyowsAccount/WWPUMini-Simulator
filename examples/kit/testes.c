/* Referência em C11. Cada bloco corresponde ao .asm de mesmo número. */
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

static int conferir(const char *nome, int a, int b, int esperado1, int esperado2) {
    int ok = a == esperado1 && b == esperado2;
    printf("%-17s OUT 1 = %3d   OUT 2 = %3d   %s\n", nome, a, b, ok ? "OK" : "FALHA");
    return !ok;
}

int main(void) {
    int falhas = 0;

    /* 01. Multiplicação por adições e leitura da RAM. */
    uint8_t ram[128] = {0};
    int contador = 6;
    while (contador > 0) {
        ram[0] += 7;
        contador--;
    }
    falhas += conferir("01 multiplicacao", ram[0], contador, 42, 0);

    /* 02. Conversão para 8 bits e saturação do SafeMode. */
    int soma = 200 + 100;
    falhas += conferir("02 overflow", (uint8_t)soma, soma > 255 ? 255 : soma, 44, 255);

    /* 03. F(0) = 0, F(1) = 1. */
    int a = 0, b = 1;
    for (int i = 0; i < 10; i++) {
        int proximo = a + b;
        a = b;
        b = proximo;
    }
    falhas += conferir("03 fibonacci", a, b, 55, 89);

    /* 04. Os mesmos dois valores digitados em IN 1 e IN 2. */
    uint8_t x = 20, y = 7;
    falhas += conferir("04 entradas", (uint8_t)(x + y), x ^ y, 27, 19);
    x = 255;
    y = 1;
    falhas += conferir("04 extra", (uint8_t)(x + y), x ^ y, 0, 254);

    /* 05. Valores antes e depois do incremento. Observe a pausa no WWPU. */
    int antes = 41;
    falhas += conferir("05 debug", antes, antes + 1, 41, 42);

    /* 06. As duas diagonais do X. */
    int acesos = 0;
    for (int linha = 0; linha < 16; linha++) {
        for (int coluna = 0; coluna < 16; coluna++) {
            if (linha == coluna || linha + coluna == 15) {
                acesos++;
            }
        }
    }
    falhas += conferir("06 gpu_x", acesos, 256 - acesos, 32, 224);

    /* 07. Endereço de 7 bits e inversão dos bits do dado. */
    int endereco = 133 & 0x7F;
    ram[endereco] = 0xA5;
    falhas += conferir("07 network", ram[endereco], ram[5] ^ 0xFF, 165, 90);

    return falhas ? EXIT_FAILURE : EXIT_SUCCESS;
}
