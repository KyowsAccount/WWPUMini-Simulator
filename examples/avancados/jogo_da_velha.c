// Jogo da Velha na WWPU Mini | variante GPU | dois jogadores, no mesmo teclado
// Marque "Teclado -> IN 2", clique fora do editor e jogue: W A S D movem o cursor, T joga (X e O se revezam), Y recomeça.
// Display de caracteres: de quem é a vez e quem venceu. Display de número: o placar (dezena = vitórias do X, unidade = do O).
// Tabuleiro de 11 x 11 lâmpadas: casas de 3 x 3 com uma lâmpada apagada entre elas. Casa vazia = um ponto no meio;
// o X são 5 lâmpadas (cantos e centro) e o O um anel de 8. Só usa print e pixel.
// Cursor: uma marca na borda da tela para a coluna (em cima e embaixo) e outra para a linha (à esquerda e à direita);
// a casa vazia escolhida vira um "+". Clock bom: ~1000 Hz.
u8 t[9];        // o tabuleiro, de cima para baixo e da esquerda para a direita: 0 vazia, 1 X, 2 O
u8 vez;         // de quem é a vez: 1 = X, 2 = O
u8 fim;         // 0 jogando, 1 alguém venceu, 2 empate
u8 jogadas;
u8 cx;          // coluna do cursor (0 a 2)
u8 cy;          // linha do cursor (0 a 2)
u8 px;          // vitórias do X
u8 po;          // vitórias do O

// 1 se o jogador p tem três em linha
u8 ganhou(u8 p) {
    if (t[0] == p && t[1] == p && t[2] == p) { return 1; }
    if (t[3] == p && t[4] == p && t[5] == p) { return 1; }
    if (t[6] == p && t[7] == p && t[8] == p) { return 1; }
    if (t[0] == p && t[3] == p && t[6] == p) { return 1; }
    if (t[1] == p && t[4] == p && t[7] == p) { return 1; }
    if (t[2] == p && t[5] == p && t[8] == p) { return 1; }
    if (t[0] == p && t[4] == p && t[8] == p) { return 1; }
    if (t[2] == p && t[4] == p && t[6] == p) { return 1; }
    return 0;
}

// refaz o desenho no buffer (a tela só muda no show())
void desenha() {
    u8 x;
    u8 y;
    u8 ox;
    u8 oy;
    u8 i = 0;
    clear_buffer();
    for (y = 0; y < 3; y++) {
        for (x = 0; x < 3; x++) {
            ox = 2 + (x << 2);
            oy = 2 + (y << 2);
            if (t[i] == 1) {
                pixel(ox, oy);
                pixel(ox + 2, oy);
                pixel(ox + 1, oy + 1);
                pixel(ox, oy + 2);
                pixel(ox + 2, oy + 2);
            } else if (t[i] == 2) {
                pixel(ox, oy);
                pixel(ox + 1, oy);
                pixel(ox + 2, oy);
                pixel(ox, oy + 1);
                pixel(ox + 2, oy + 1);
                pixel(ox, oy + 2);
                pixel(ox + 1, oy + 2);
                pixel(ox + 2, oy + 2);
            } else {
                pixel(ox + 1, oy + 1);
            }
            i++;
        }
    }
    if (fim == 0) {
        ox = 3 + (cx << 2);
        oy = 3 + (cy << 2);
        pixel(ox, 0);
        pixel(ox, 14);
        pixel(0, oy);
        pixel(14, oy);
        if (t[cy * 3 + cx] == 0) {
            pixel(ox, oy - 1);
            pixel(ox, oy + 1);
            pixel(ox - 1, oy);
            pixel(ox + 1, oy);
        }
    }
}

void main() {
    u8 k;
    u8 ultimo = 0;      // teclas do passo anterior: só o que acabou de ser apertado conta
    u8 nov;
    u8 i;
    u8 reiniciar = 1;
    u8 redesenhar = 0;
    px = 0;
    po = 0;
    while (1) {
        if (reiniciar != 0) {
            for (i = 0; i < 9; i++) {
                t[i] = 0;
            }
            vez = 1;
            fim = 0;
            jogadas = 0;
            cx = 1;
            cy = 1;
            reiniciar = 0;
            redesenhar = 1;
            print("Vez: X");
            number(px * 10 + po);
        }
        k = inp(2);
        nov = k & ~ultimo;
        ultimo = k;
        if ((nov & 32) != 0) {
            reiniciar = 1;
        } else if (fim == 0 && nov != 0) {
            if ((nov & 1) != 0) {
                if (cy > 0) { cy--; }
            } else if ((nov & 2) != 0) {
                if (cx > 0) { cx--; }
            } else if ((nov & 4) != 0) {
                if (cy < 2) { cy++; }
            } else if ((nov & 8) != 0) {
                if (cx < 2) { cx++; }
            } else if ((nov & 16) != 0) {
                i = cy * 3 + cx;
                if (t[i] == 0) {
                    t[i] = vez;
                    jogadas++;
                    if (ganhou(vez) != 0) {
                        fim = 1;
                        if (vez == 1) {
                            px++;
                            print("X venceu!");
                        } else {
                            po++;
                            print("O venceu!");
                        }
                        number(px * 10 + po);
                    } else if (jogadas == 9) {
                        fim = 2;
                        print("Empate!");
                    } else {
                        vez = 3 - vez;
                        if (vez == 1) {
                            print("Vez: X");
                        } else {
                            print("Vez: O");
                        }
                    }
                }
            }
            redesenhar = 1;
        }
        if (redesenhar != 0) {
            desenha();
            show();
            redesenhar = 0;
        }
    }
}
