// CRC-32 (o mesmo do zip e do PNG) de uma mensagem, na WWPU Mini | qualquer variante
// A conta é de 32 bits em uma máquina de 8: o CRC fica em 4 bytes (c0 = mais significativo) e cada deslocamento de
// 1 bit passa o bit que sai de um byte para o seguinte. Mensagem de teste: "123456789", cujo CRC-32 oficial é CBF43926.
// A resposta sai em OUT 1, byte a byte: CB F4 39 26 (confira na aba Portas, base hexadecimal).
void main() {
    u8 c0 = 255;
    u8 c1 = 255;
    u8 c2 = 255;
    u8 c3 = 255;
    u8 i;
    u8 k;
    u8 lsb;

    for (i = 0; i < 9; i++) {
        c3 ^= 0x31 + i;                      // próximo caractere: '1' (0x31) até '9' (0x39)
        for (k = 0; k < 8; k++) {
            lsb = c3 & 1;                    // bit que vai sair
            c3 = (c3 >> 1) | (c2 << 7);      // desloca o CRC inteiro 1 bit para a direita
            c2 = (c2 >> 1) | (c1 << 7);
            c1 = (c1 >> 1) | (c0 << 7);
            c0 = c0 >> 1;
            if (lsb != 0) {                  // polinômio 0xEDB88320
                c0 ^= 0xED;
                c1 ^= 0xB8;
                c2 ^= 0x83;
                c3 ^= 0x20;
            }
        }
    }
    out(1, c0 ^ 255);                        // inverte tudo no fim
    out(1, c1 ^ 255);
    out(1, c2 ^ 255);
    out(1, c3 ^ 255);
}
