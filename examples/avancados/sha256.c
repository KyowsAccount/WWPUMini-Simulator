// SHA-256 de "abc" na WWPU Mini | variante Network | RAM: escolha 1 KB (ou mais) no seletor "RAM"
// Palavras de 32 bits ficam em 4 bytes, o mais significativo primeiro (big-endian). A conta é toda feita byte a byte:
// somas com vai-um, rotações (primeiro por bytes, depois bit a bit) e deslocamentos. Entrada: a mensagem "abc" já
// preenchida (padding) num bloco de 64 bytes. Resposta, em OUT 1, byte a byte (32 bytes):
//   BA 78 16 BF 8F 01 CF EA 41 41 40 DE 5D AE 22 23 B0 03 61 A3 96 17 7A 9C B4 10 FF 61 F2 00 15 AD
// A tabela K (64 constantes de 32 bits) ocupa 256 bytes, por isso precisa de mais RAM que os 128 bytes originais.
u8 w[64];                       // 16 palavras do bloco (buffer circular do cronograma de mensagem)
u8 v[32];                       // a b c d e f g h
u8 h[32] = {0x6A, 0x09, 0xE6, 0x67, 0xBB, 0x67, 0xAE, 0x85, 0x3C, 0x6E, 0xF3, 0x72, 0xA5, 0x4F, 0xF5, 0x3A,
            0x51, 0x0E, 0x52, 0x7F, 0x9B, 0x05, 0x68, 0x8C, 0x1F, 0x83, 0xD9, 0xAB, 0x5B, 0xE0, 0xCD, 0x19};
u8 x[4];                        // operando
u8 y[4];                        // operando girado
u8 z[4];                        // acumulador de XOR
u8 s[4];                        // soma em andamento
u8 u[4];                        // T1
u8 kk[4];                       // K[t] da rodada
u8 k0[64] = {
   0x42, 0x71, 0xB5, 0xE9, 0x39, 0x59, 0x92, 0xAB, 0xD8, 0x12, 0x24, 0x55, 0x72, 0x80, 0x9B, 0xC1,
   0xE4, 0xEF, 0x0F, 0x24, 0x2D, 0x4A, 0x5C, 0x76, 0x98, 0xA8, 0xB0, 0xBF, 0xC6, 0xD5, 0x06, 0x14,
   0x27, 0x2E, 0x4D, 0x53, 0x65, 0x76, 0x81, 0x92, 0xA2, 0xA8, 0xC2, 0xC7, 0xD1, 0xD6, 0xF4, 0x10,
   0x19, 0x1E, 0x27, 0x34, 0x39, 0x4E, 0x5B, 0x68, 0x74, 0x78, 0x84, 0x8C, 0x90, 0xA4, 0xBE, 0xC6};
u8 k1[64] = {
   0x8A, 0x37, 0xC0, 0xB5, 0x56, 0xF1, 0x3F, 0x1C, 0x07, 0x83, 0x31, 0x0C, 0xBE, 0xDE, 0xDC, 0x9B,
   0x9B, 0xBE, 0xC1, 0x0C, 0xE9, 0x74, 0xB0, 0xF9, 0x3E, 0x31, 0x03, 0x59, 0xE0, 0xA7, 0xCA, 0x29,
   0xB7, 0x1B, 0x2C, 0x38, 0x0A, 0x6A, 0xC2, 0x72, 0xBF, 0x1A, 0x4B, 0x6C, 0x92, 0x99, 0x0E, 0x6A,
   0xA4, 0x37, 0x48, 0xB0, 0x1C, 0xD8, 0x9C, 0x2E, 0x8F, 0xA5, 0xC8, 0xC7, 0xBE, 0x50, 0xF9, 0x71};
u8 k2[64] = {
   0x2F, 0x44, 0xFB, 0xDB, 0xC2, 0x11, 0x82, 0x5E, 0xAA, 0x5B, 0x85, 0x7D, 0x5D, 0xB1, 0x06, 0xF1,
   0x69, 0x47, 0x9D, 0xA1, 0x2C, 0x84, 0xA9, 0x88, 0x51, 0xC6, 0x27, 0x7F, 0x0B, 0x91, 0x63, 0x29,
   0x0A, 0x21, 0x6D, 0x0D, 0x73, 0x0A, 0xC9, 0x2C, 0xE8, 0x66, 0x8B, 0x51, 0xE8, 0x06, 0x35, 0xA0,
   0xC1, 0x6C, 0x77, 0xBC, 0x0C, 0xAA, 0xCA, 0x6F, 0x82, 0x63, 0x78, 0x02, 0xFF, 0x6C, 0xA3, 0x78};
u8 k3[64] = {
   0x98, 0x91, 0xCF, 0xA5, 0x5B, 0xF1, 0xA4, 0xD5, 0x98, 0x01, 0xBE, 0xC3, 0x74, 0xFE, 0xA7, 0x74,
   0xC1, 0x86, 0xC6, 0xCC, 0x6F, 0xAA, 0xDC, 0xDA, 0x52, 0x6D, 0xC8, 0xC7, 0xF3, 0x47, 0x51, 0x67,
   0x85, 0x38, 0xFC, 0x13, 0x54, 0xBB, 0x2E, 0x85, 0xA1, 0x4B, 0x70, 0xA3, 0x19, 0x24, 0x85, 0x70,
   0x16, 0x08, 0x4C, 0xB5, 0xB3, 0x4A, 0x4F, 0xF3, 0xEE, 0x6F, 0x14, 0x08, 0xFA, 0xEB, 0xF7, 0xF2};

// y = x girado q bytes e r bits para a direita (q em 0..3, r em 0..7); z ^= y
void rotx(u8 q, u8 r) {
    u8 i; u8 c; u8 lo;
    for (i = 0; i < 4; i++) { y[i] = x[(i - q) & 3]; }
    for (c = 0; c < r; c++) {
        lo = y[3] & 1;
        y[3] = (y[3] >> 1) | (y[2] << 7);
        y[2] = (y[2] >> 1) | (y[1] << 7);
        y[1] = (y[1] >> 1) | (y[0] << 7);
        y[0] = (y[0] >> 1) | (lo << 7);
    }
    for (i = 0; i < 4; i++) { z[i] ^= y[i]; }
}

// y = x deslocado q bytes e r bits para a direita (entram zeros); z ^= y
void shrx(u8 q, u8 r) {
    u8 i; u8 c;
    for (i = 0; i < 4; i++) {
        if (i < q) { y[i] = 0; } else { y[i] = x[(i - q) & 3]; }
    }
    for (c = 0; c < r; c++) {
        y[3] = (y[3] >> 1) | (y[2] << 7);
        y[2] = (y[2] >> 1) | (y[1] << 7);
        y[1] = (y[1] >> 1) | (y[0] << 7);
        y[0] = y[0] >> 1;
    }
    for (i = 0; i < 4; i++) { z[i] ^= y[i]; }
}

// s += x (32 bits, com vai-um de byte para byte)
void addx() {
    u8 i; u8 c; u8 f; u8 t;
    c = 0;
    for (i = 3; i < 4; i--) {
        t = s[i] + x[i]; f = 0; if (t < x[i]) { f = 1; }
        t += c; if (t < c) { f = 1; }
        s[i] = t; c = f;
    }
}

void main() {
    u8 i; u8 j; u8 t; u8 a; u8 b; u8 c;
    for (i = 0; i < 64; i++) { w[i] = 0; }
    w[0] = 0x61; w[1] = 0x62; w[2] = 0x63; w[3] = 0x80; w[63] = 0x18;   // "abc", 1 e o tamanho (24 bits)
    for (i = 0; i < 32; i++) { v[i] = h[i]; }
    for (t = 0; t < 64; t++) {
        j = (t & 15) << 2;
        if (t >= 16) {
            // W[t] = s1(W[t-2]) + W[t-7] + s0(W[t-15]) + W[t-16]
            a = ((t - 2) & 15) << 2;
            for (i = 0; i < 4; i++) { x[i] = w[a + i]; z[i] = 0; }
            rotx(2, 1); rotx(2, 3); shrx(1, 2);
            for (i = 0; i < 4; i++) { s[i] = z[i]; }
            a = ((t - 7) & 15) << 2;
            for (i = 0; i < 4; i++) { x[i] = w[a + i]; }
            addx();
            a = ((t - 15) & 15) << 2;
            for (i = 0; i < 4; i++) { x[i] = w[a + i]; z[i] = 0; }
            rotx(0, 7); rotx(2, 2); shrx(0, 3);
            for (i = 0; i < 4; i++) { x[i] = z[i]; }
            addx();
            for (i = 0; i < 4; i++) { x[i] = w[j + i]; }
            addx();
            for (i = 0; i < 4; i++) { w[j + i] = s[i]; }
        }
        // T1 = h + S1(e) + Ch(e,f,g) + K[t] + W[t]
        for (i = 0; i < 4; i++) { x[i] = v[16 + i]; z[i] = 0; }
        rotx(0, 6); rotx(1, 3); rotx(3, 1);
        for (i = 0; i < 4; i++) { s[i] = z[i]; }
        for (i = 0; i < 4; i++) { x[i] = v[28 + i]; }
        addx();
        for (i = 0; i < 4; i++) { x[i] = v[24 + i] ^ (v[16 + i] & (v[20 + i] ^ v[24 + i])); }
        addx();
        x[0] = k0[t]; x[1] = k1[t]; x[2] = k2[t]; x[3] = k3[t];
        addx();
        for (i = 0; i < 4; i++) { x[i] = w[j + i]; }
        addx();
        for (i = 0; i < 4; i++) { u[i] = s[i]; }
        // T2 = S0(a) + Maj(a,b,c)
        for (i = 0; i < 4; i++) { x[i] = v[i]; z[i] = 0; }
        rotx(0, 2); rotx(1, 5); rotx(2, 6);
        for (i = 0; i < 4; i++) { s[i] = z[i]; }
        for (i = 0; i < 4; i++) { x[i] = (v[i] & v[4 + i]) | (v[8 + i] & (v[i] | v[4 + i])); }
        addx();
        // h=g g=f f=e e=d+T1 d=c c=b b=a a=T1+T2
        for (i = 27; i < 28; i--) { v[i + 4] = v[i]; }
        for (i = 0; i < 4; i++) { x[i] = s[i]; s[i] = u[i]; }
        addx();                                                   // s = T1 + T2
        for (i = 0; i < 4; i++) { x[i] = s[i]; s[i] = v[16 + i]; }
        for (i = 0; i < 4; i++) { v[i] = x[i]; }               // a = T1 + T2
        for (i = 0; i < 4; i++) { x[i] = u[i]; }
        addx();                                                   // s = d + T1
        for (i = 0; i < 4; i++) { v[16 + i] = s[i]; }          // e = d + T1
    }
    for (j = 0; j < 32; j += 4) {
        for (i = 0; i < 4; i++) { s[i] = h[j + i]; x[i] = v[j + i]; }
        addx();
        for (i = 0; i < 4; i++) { h[j + i] = s[i]; }
    }
    for (i = 0; i < 32; i++) { out(1, h[i]); }
}
