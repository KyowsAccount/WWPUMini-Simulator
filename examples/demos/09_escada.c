// Escada de luz em C | variante GPU
// puts("texto") escreve no display de caracteres, pixel(x, y) liga um ponto do buffer, show() mostra o desenho na tela
// e read_pixel(x, y) le o buffer: o programa conta as lampadas acesas (31) e mostra o total no display de numero.
void main() {
    u8 x;
    u8 y;
    u8 acesos = 0;
    puts("Escada");
    for (x = 0; x < 16; x++) {
        pixel(x, x);
        if (x < 15) {
            pixel(x + 1, x);
        }
    }
    show();
    for (y = 0; y < 16; y++) {
        for (x = 0; x < 16; x++) {
            acesos += read_pixel(x, y);
        }
    }
    number(acesos);
}
