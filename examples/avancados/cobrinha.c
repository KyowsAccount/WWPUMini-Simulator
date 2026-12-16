// Jogo da Cobrinha (snake) na WWPU Mini | variante GPU | usa print, pixel e o teclado em IN 2
// Marque "Teclado -> IN 2", clique fora do editor e jogue: W A S D viram a cobra (voltar de costas não vale), T ou Y recomeça.
// A cobra anda sozinha, uma casa por quadro, e cresce ao comer a comida (a lâmpada que pisca). Bater na parede ou nela mesma
// termina a partida ("Fim de jogo"); com 16 pedaços você vence. Display de número: pontos (a cobra começa com 3 pedaços).
// Velocidade = clock: cada quadro gasta ~260 instruções, então use o clock máximo (2000 Hz, uns 7 quadros por segundo).
// Como a GPU só acende lâmpadas, a cada quadro o desenho é apagado (clear_buffer) e refeito do zero; os 16 pedaços ficam em
// dois vetores com índice fixo (rápido), e o quadro seguinte consulta o desenho anterior com read_pixel para achar colisões.
u8 bx[16];      // coluna de cada pedaço (0 = cabeça)
u8 by[16];      // linha de cada pedaço
u8 tam;         // quantos pedaços a cobra tem (3 a 16)
u8 fx;          // comida
u8 fy;
u8 seed;        // gerador de números "aleatórios" (muda a cada quadro)
u8 quadro;      // conta quadros: a comida pisca
u8 tecla;       // teclas vistas desde o último quadro (um toque rápido não se perde)

// 1 se algum pedaço da cobra está na casa (x, y)
u8 ocupado(u8 x, u8 y) {
    if (bx[0] == x && by[0] == y) { return 1; }
    if (bx[1] == x && by[1] == y) { return 1; }
    if (bx[2] == x && by[2] == y) { return 1; }
    if (tam > 3 && bx[3] == x && by[3] == y) { return 1; }
    if (tam > 4 && bx[4] == x && by[4] == y) { return 1; }
    if (tam > 5 && bx[5] == x && by[5] == y) { return 1; }
    if (tam > 6 && bx[6] == x && by[6] == y) { return 1; }
    if (tam > 7 && bx[7] == x && by[7] == y) { return 1; }
    if (tam > 8 && bx[8] == x && by[8] == y) { return 1; }
    if (tam > 9 && bx[9] == x && by[9] == y) { return 1; }
    if (tam > 10 && bx[10] == x && by[10] == y) { return 1; }
    if (tam > 11 && bx[11] == x && by[11] == y) { return 1; }
    if (tam > 12 && bx[12] == x && by[12] == y) { return 1; }
    if (tam > 13 && bx[13] == x && by[13] == y) { return 1; }
    if (tam > 14 && bx[14] == x && by[14] == y) { return 1; }
    if (tam > 15 && bx[15] == x && by[15] == y) { return 1; }
    return 0;
}

// apaga e refaz o desenho: a cobra, a comida (que pisca) e mostra na tela
void desenha() {
    clear_buffer();
    pixel(bx[0], by[0]);
    pixel(bx[1], by[1]);
    pixel(bx[2], by[2]);
    if (tam > 3) { pixel(bx[3], by[3]); }
    if (tam > 4) { pixel(bx[4], by[4]); }
    if (tam > 5) { pixel(bx[5], by[5]); }
    if (tam > 6) { pixel(bx[6], by[6]); }
    if (tam > 7) { pixel(bx[7], by[7]); }
    if (tam > 8) { pixel(bx[8], by[8]); }
    tecla |= inp(2);                // olha o teclado de novo no meio do desenho
    if (tam > 9) { pixel(bx[9], by[9]); }
    if (tam > 10) { pixel(bx[10], by[10]); }
    if (tam > 11) { pixel(bx[11], by[11]); }
    if (tam > 12) { pixel(bx[12], by[12]); }
    if (tam > 13) { pixel(bx[13], by[13]); }
    if (tam > 14) { pixel(bx[14], by[14]); }
    if (tam > 15) { pixel(bx[15], by[15]); }
    if ((quadro & 1) == 0) {
        pixel(fx, fy);
    }
    show();
    tecla |= inp(2);
}

void main() {
    u8 dx = 1;                      // direção: 1 = +1, 255 = -1 (a máquina só tem 8 bits sem sinal)
    u8 dy = 0;
    u8 nx;
    u8 ny;
    u8 come;
    u8 vivo = 0;
    u8 novo = 1;
    u8 comida = 0;                  // 1 = falta sortear onde fica a comida
    u8 redesenhar = 0;
    seed = 1;
    quadro = 0;
    tecla = 0;
    while (1) {
        if (novo != 0) {
            tam = 3;
            bx[0] = 8; by[0] = 8;
            bx[1] = 7; by[1] = 8;
            bx[2] = 6; by[2] = 8;
            dx = 1;
            dy = 0;
            vivo = 1;
            novo = 0;
            comida = 1;
            redesenhar = 1;
            print("Cobrinha");
            print(0);
        } else if (vivo != 0) {
            tecla |= inp(2);
            seed = seed * 5 + 1;
            quadro++;
            if ((tecla & 1) != 0 && dy != 1) { dx = 0; dy = 255; }          // W: sobe
            else if ((tecla & 2) != 0 && dx != 1) { dx = 255; dy = 0; }     // A: esquerda
            else if ((tecla & 4) != 0 && dy != 255) { dx = 0; dy = 1; }     // S: desce
            else if ((tecla & 8) != 0 && dx != 255) { dx = 1; dy = 0; }     // D: direita
            tecla = 0;
            nx = bx[0] + dx;
            ny = by[0] + dy;
            come = 0;
            if (((nx | ny) & 240) != 0) {
                vivo = 0;                                                      // bateu na parede
            } else if (nx == fx && ny == fy) {
                come = 1;
            } else if (read_pixel(nx, ny) != 0) {
                vivo = 0;                                                      // bateu nela mesma
            }
            if (vivo != 0) {
                if (come != 0) {
                    tam++;
                }
            bx[15] = bx[14]; by[15] = by[14];
            bx[14] = bx[13]; by[14] = by[13];
            bx[13] = bx[12]; by[13] = by[12];
            bx[12] = bx[11]; by[12] = by[11];
            bx[11] = bx[10]; by[11] = by[10];
            bx[10] = bx[9]; by[10] = by[9];
            bx[9] = bx[8]; by[9] = by[8];
            bx[8] = bx[7]; by[8] = by[7];
            bx[7] = bx[6]; by[7] = by[6];
            bx[6] = bx[5]; by[6] = by[5];
            bx[5] = bx[4]; by[5] = by[4];
            bx[4] = bx[3]; by[4] = by[3];
            bx[3] = bx[2]; by[3] = by[2];
            bx[2] = bx[1]; by[2] = by[1];
            bx[1] = bx[0]; by[1] = by[0];
                bx[0] = nx;
                by[0] = ny;
                if (come != 0) {
                    print(tam - 3);
                    comida = 1;
                    if (tam == 16) {
                        vivo = 0;
                        print("Voce venceu!");
                    }
                }
                redesenhar = 1;
            } else {
                print("Fim de jogo");
            }
        } else {
            if ((inp(2) & 48) != 0) {      // T ou Y
                novo = 1;
            }
        }
        if (comida != 0 && vivo != 0) {
            comida = 0;
            fx = seed & 15;
            fy = (seed >> 4) & 15;
            while (ocupado(fx, fy) != 0) {
                seed = seed * 5 + 1;
                fx = seed & 15;
                fy = (seed >> 4) & 15;
            }
        }
        if (redesenhar != 0) {
            desenha();
            redesenhar = 0;
        }
    }
}
