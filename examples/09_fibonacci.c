// Sequência de Fibonacci em C: escreve na saída 1 todos os termos que cabem em 8 bits.
// Aperte F5 (com a linguagem C selecionada) e depois "Até HLT/BP".
void main() {
    u8 a = 1;
    u8 b = 1;
    u8 i;
    for (i = 0; i < 13; i++) {
        out(1, a);
        u8 proximo = a + b;
        a = b;
        b = proximo;
    }
}
