// Contador de 0 a 255 no display de número (abaixo da tela de lâmpadas) | variante GPU
// number(i) manda o valor para o display de número; o texto vai para o display de caracteres.
// Ao chegar em 255 o programa termina (um for com i <= 255 nunca acabaria: u8 dá a volta de 255 para 0).
// Dica: o programa inteiro leva ~16.000 ciclos (cada número custa ~60): a 1000 Hz são uns 16 s; ou use "Até HLT/BP" para ver só o fim.
void main() {
    u8 i = 0;
    puts("Contando...");
    while (1) {
        number(i);
        if (i == 255) {
            break;
        }
        i++;
    }
    puts("Chegou em 255");
}
