// Teste de Network (variante Network)
// 1) Autoteste da RAM indireta: grava 64 bytes e confere em outra ordem. Em C, o índice variável de vetor vira
//    OUT 6 + STRX/LODX. OUT 4 = erros (0 = tudo certo) e OUT 5 = soma dos 64 bytes (224).
// 2) Eco de rede: espere um byte em IN 2 (digite o valor no campo "IN 2" da aba Portas, ou use o teclado). Cada byte
//    é guardado e confirmado com OUT 1 = 255 (que limpa IN 1 e IN 2). O byte 250 (Enter) fecha a mensagem e o programa
//    responde com ela ao contrário: OUT 3 = IP de destino (1), OUT 2 = os bytes e, por fim, 250. OUT 4 = tamanho.
// 3) IN 1 (usuário) diferente de zero pede o relatório do autoteste: OUT 3 = 1, OUT 2 = erros, OUT 2 = soma, OUT 2 = 250.
u8 tab[64];
u8 msg[16];

void main() {
    u8 i;
    u8 n = 0;
    u8 b;
    u8 erros = 0;
    u8 soma = 0;

    for (i = 0; i < 64; i++) {
        tab[i] = i * 3 + 1;                  // escreve pela RAM indireta
    }
    for (i = 63; i < 64; i--) {              // confere de trás para frente
        if (tab[i] != i * 3 + 1) {
            erros++;
        }
        soma += tab[i];
    }
    out(4, erros);
    out(5, soma);

    while (1) {
        if (inp(1) != 0) {                   // pedido do usuário: manda o relatório
            out(1, 255);
            out(3, 1);
            out(2, erros);
            out(2, soma);
            out(2, 250);
        }
        b = inp(2);
        if (b != 0) {
            out(1, 255);                     // confirma o byte: limpa IN 1 e IN 2
            if (b == 250) {                  // Enter: responde com a mensagem ao contrário
                out(3, 1);
                for (i = n; i > 0; i--) {
                    out(2, msg[i - 1]);
                }
                out(2, 250);
                out(4, n);
                n = 0;
            } else if (n < 16) {
                msg[n] = b;
                n++;
            }
        }
    }
}
