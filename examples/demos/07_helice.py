# Demo 07 | GPU | Hélice (moinho de vento) girando sem parar
# Cada quadro limpa o buffer, desenha duas linhas retas que se cruzam no centro da tela (a 2ª é a 1ª girada 90 graus)
# e mostra na tela. O ponto da ponta percorre a borda da tela; como a figura se repete a cada 90 graus,
# basta percorrer um lado (15 quadros) para completar um quarto de volta. OUT 1 conta os quartos de volta.
# Dica: GPU + "Executar" + clock de ~300 Hz (o padrão de 0,14 Hz é lento demais para ver o giro).
CSB = 7
DRW = 1
MBS = 4

def pa(x, y):
    # linha de (x, y) até o ponto oposto (15 - x, 15 - y), passando pelo centro
    out(3, x)
    out(5, y)
    out(2, 15 - x)
    out(4, 15 - y)
    out(6, DRW)

def quadro(x, y):
    out(6, CSB)
    pa(x, y)                # a 1ª linha
    pa(15 - y, x)           # a 2ª: a mesma girada 90 graus
    out(6, MBS)

quartos = 0
while True:
    for i in range(15):
        quadro(i, 0)
    quartos += 1
    out(1, quartos)
