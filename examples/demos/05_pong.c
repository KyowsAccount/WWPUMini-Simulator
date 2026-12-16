// Demo 05 | GPU | Pong que joga sozinho
// As duas raquetes (3 pixels) seguem a bola, mas cada uma erra de propósito a cada 4ª defesa:
// nessa vez a mira cai 4 pixels fora da bola e ela passa.
// A bola quica em cima e embaixo; quando passa de uma raquete, o outro lado marca ponto e a bola é sacada de novo.
// OUT 1 é o placar: com a base hexadecimal, o 1º dígito são os pontos da esquerda e o 2º os da direita
// (as portas OUT 2 a 6 pertencem à GPU). Dica: GPU + "Executar" + clock de ~150 Hz.
#define DRW 1
#define MBS 4
#define CSB 7
#define PND 14

void raquete(u8 x, u8 topo) {
    out(3, x);
    out(5, topo);
    out(2, x);
    out(4, topo + 2);
    out(6, DRW);                 // linha vertical de 3 pixels
}

void main() {
    u8 pl = 6;                   // topo da raquete esquerda
    u8 pr = 6;                   // topo da raquete direita
    u8 bx = 7;
    u8 by = 7;
    u8 dx = 1;                   // 1 = vai para a direita, 255 (-1) = vai para a esquerda
    u8 dy = 1;
    u8 pe = 0;
    u8 pd = 0;
    u8 f = 0;                    // contador de quadros
    u8 el = 1;                   // mira da esquerda: 1 acerta o centro; 4 erra
    u8 er = 1;
    u8 nl = 0;                   // defesas de cada lado
    u8 nr = 0;

    while (1) {
        out(6, CSB);
        raquete(0, pl);
        raquete(15, pr);
        out(3, bx);
        out(5, by);
        out(6, PND);
        out(6, MBS);

        bx += dx;
        by += dy;
        if (by == 0 || by == 15) {
            dy = -dy;
        }
        if (bx == 0 && by - pl >= 3) {           // passou da raquete esquerda
            pd++;
            out(1, ((pe & 15) << 4) | (pd & 15));
            bx = 7;
            by = (f & 7) + 4;
            dx = -1;                             // saca para quem errou
            el = 1;                              // e ele volta a mirar certo
        } else if (bx == 15 && by - pr >= 3) {   // passou da raquete direita
            pe++;
            out(1, ((pe & 15) << 4) | (pd & 15));
            bx = 8;
            by = (f & 7) + 4;
            dx = 1;
            er = 1;
        } else if (bx == 0 || bx == 15) {
            dx = -dx;                            // defendeu: rebate
            if (bx == 0) {
                nl++;
                el = ((nl & 3) == 0) ? 4 : 1;    // a 4ª defesa mira errado
            } else {
                nr++;
                er = ((nr & 3) == 0) ? 4 : 1;
            }
        }

        f++;
        if (pl + 2 < by + el && pl < 13) {       // o centro da raquete (topo + 1) persegue by + erro - 1
            pl++;
        } else if (pl + 2 > by + el && pl > 0) {
            pl--;
        }
        if (pr + 2 < by + er && pr < 13) {
            pr++;
        } else if (pr + 2 > by + er && pr > 0) {
            pr--;
        }
    }
}
