// SHA-1 de "abc" na WWPU Mini | variante Network (o índice variável de vetor usa STRX/LODX) | RAM padrão (128 bytes)
// Palavras de 32 bits em 4 bytes (big-endian). Só 80 rodadas de somas com vai-um, rotações e XOR byte a byte.
// Resposta em OUT 1, byte a byte (20 bytes): A9 99 3E 36 47 06 81 6A BA 3E 25 71 78 50 C2 6C 9C D0 D8 9D
u8 w[64];                       // bloco de 16 palavras (big-endian), buffer circular do cronograma
u8 h[20] = {0x67,0x45,0x23,0x01, 0xEF,0xCD,0xAB,0x89, 0x98,0xBA,0xDC,0xFE, 0x10,0x32,0x54,0x76, 0xC3,0xD2,0xE1,0xF0};
u8 v[20];                       // a b c d e
u8 s[4];                        // soma da rodada
u8 k[4];                        // constante K da fase atual

void main() {
    u8 i; u8 j; u8 t; u8 fase; u8 n20; u8 c; u8 x; u8 b; u8 f;
    for (i = 0; i < 64; i++) { w[i] = 0; }
    w[0] = 0x61; w[1] = 0x62; w[2] = 0x63; w[3] = 0x80; w[63] = 0x18;
    for (i = 0; i < 20; i++) { v[i] = h[i]; }
    fase = 0; n20 = 20;
    for (t = 0; t < 80; t++) {
        if (n20 == 20) {
            if (fase == 0) { k[0] = 0x5A; k[1] = 0x82; k[2] = 0x79; k[3] = 0x99; }
            else if (fase == 1) { k[0] = 0x6E; k[1] = 0xD9; k[2] = 0xEB; k[3] = 0xA1; }
            else if (fase == 2) { k[0] = 0x8F; k[1] = 0x1B; k[2] = 0xBC; k[3] = 0xDC; }
            else { k[0] = 0xCA; k[1] = 0x62; k[2] = 0xC1; k[3] = 0xD6; }
        }
        j = (t & 15) << 2;
        if (t >= 16) {
            for (i = 0; i < 4; i++) {
                s[i] = w[((t - 3) & 15) * 4 + i] ^ w[((t - 8) & 15) * 4 + i] ^ w[((t - 14) & 15) * 4 + i] ^ w[j + i];
            }
            for (i = 0; i < 4; i++) {
                w[j + i] = (s[i] << 1) | (s[(i + 1) & 3] >> 7);
            }
        }
        c = 0;
        for (i = 3; i < 4; i--) {
            x = c; c = 0;
            b = (v[i] << 5) | (v[(i + 1) & 3] >> 3);  x += b; if (x < b) { c++; }
            if (fase == 0) { f = v[12 + i] ^ (v[4 + i] & (v[8 + i] ^ v[12 + i])); }
            else if (fase == 2) { f = (v[4 + i] & v[8 + i]) | (v[12 + i] & (v[4 + i] | v[8 + i])); }
            else { f = v[4 + i] ^ v[8 + i] ^ v[12 + i]; }
            x += f; if (x < f) { c++; }
            b = v[16 + i]; x += b; if (x < b) { c++; }
            b = k[i]; x += b; if (x < b) { c++; }
            b = w[j + i]; x += b; if (x < b) { c++; }
            s[i] = x;
        }
        for (i = 15; i < 16; i--) { v[i + 4] = v[i]; }
        x = v[11];
        for (i = 11; i > 8; i--) { v[i] = (v[i] >> 2) | (v[i - 1] << 6); }
        v[8] = (v[8] >> 2) | (x << 6);
        for (i = 0; i < 4; i++) { v[i] = s[i]; }
        n20--;
        if (n20 == 0) { fase++; n20 = 20; }
    }
    for (j = 0; j < 20; j += 4) {
        c = 0;
        for (i = 3; i < 4; i--) {
            x = h[j + i]; b = v[j + i];
            x += b; f = 0; if (x < b) { f = 1; }
            x += c; if (x < c) { f = 1; }
            c = f;
            h[j + i] = x;
        }
    }
    for (i = 0; i < 20; i++) { out(1, h[i]); }
}
