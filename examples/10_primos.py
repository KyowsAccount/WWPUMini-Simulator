# Números primos menores que 50 em Python: escreve cada primo na saída 1.
# Selecione Python na lista de linguagens, aperte F5 e depois "Até HLT/BP".
def eh_primo(n):
    if n < 2:
        return 0
    d = 2
    while d * d <= n:
        if n % d == 0:
            return 0
        d += 1
    return 1

for numero in range(2, 50):
    if eh_primo(numero):
        out(1, numero)
