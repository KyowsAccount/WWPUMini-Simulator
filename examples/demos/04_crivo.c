// Demo 04 | GPU | Crivo de Eratóstenes na tela 16 x 16
// O pixel n (coluna n % 16, linha n / 16) representa o número n, de 0 a 255.
// O crivo acende os múltiplos de cada primo, um por um (dá para ver as "tabuadas" aparecendo).
// No fim, os pixels APAGADOS (fora o 0 e o 1) são os números primos, e OUT 1 mostra quantos são: 54.
#define PND 14
#define MBS 4
#define PXD 11

void acende(u8 n) {
    out(3, n & 15);          // x0 = n % 16
    out(5, n >> 4);          // y0 = n / 16
    out(6, PND);             // liga o pixel no buffer de vídeo
}

u8 aceso(u8 n) {
    out(3, n & 15);
    out(5, n >> 4);
    out(6, PXD);             // lê o pixel do buffer e devolve em IN 1
    return inp(1);
}

void main() {
    u8 p;
    u8 m;
    u8 prox;
    u8 n;
    u8 primos = 0;

    for (p = 2; p <= 15; p++) {              // basta ir até 15: 16 * 16 já não cabe em 8 bits
        if (!aceso(p)) {                     // p apagado: p é primo
            m = p * p;                       // os múltiplos menores já foram riscados
            while (1) {
                acende(m);
                out(6, MBS);                 // mostra o progresso
                prox = m + p;
                if (prox < m) {              // passou de 255 e deu a volta
                    break;
                }
                m = prox;
            }
        }
    }

    for (n = 2; n != 0; n++) {               // conta os apagados de 2 a 255 (n volta a 0 depois do 255)
        if (!aceso(n)) {
            primos++;
        }
    }
    out(1, primos);                          // 54
}
