// Ordenação por bolhas em C: ordena 6 valores e escreve na saída 1, do menor ao maior.
// O índice do vetor é uma variável, então o compilador gera uma cadeia de comparações
// (na variante Network ele usa STRX/LODX, que é bem mais curto). Cada acesso com índice
// variável custa umas 4 instruções por elemento: vetores grandes não cabem nas 256.
u8 v[6] = {42, 7, 99, 3, 250, 18};

void main() {
    u8 i, j, t;
    for (i = 0; i < 5; i++) {
        for (j = 0; j < 5 - i; j++) {
            if (v[j] > v[j + 1]) {
                t = v[j];
                v[j] = v[j + 1];
                v[j + 1] = t;
            }
        }
    }
    for (i = 0; i < 6; i++) {
        out(1, v[i]);
    }
}
