# Tron (cobra de luz) | GPU | teclado em IN 2
# Marque "Teclado -> IN 2", clique fora do editor e jogue: W cima, A esquerda, S baixo, D direita.
# A cobra anda sozinha e deixa rastro. Bater na parede ou no próprio rastro termina a partida (aparece um X).
# T ou Y começam de novo. OUT 1 = pontos (casas percorridas). A velocidade é o clock: ~400 Hz é tranquilo, 1000 Hz é difícil.
CSB = 7
PND = 14
PXD = 11
DRW = 1
MBS = 4

while True:
    out(6, CSB)                          # tela nova
    x = 8
    y = 8
    dx = 1                               # 1 = +1, 255 = -1 (a máquina só tem 8 bits sem sinal)
    dy = 0
    pontos = 0
    vivo = 1
    out(3, x)
    out(5, y)
    out(6, PND)
    out(6, MBS)
    out(1, 0)

    while vivo:
        for k in range(12):              # lê o teclado várias vezes por passo, para um toque rápido não se perder
            t = inp(2)
            if (t & 1) != 0 and dy == 0:         # W: sobe
                dx = 0
                dy = 255
            elif (t & 2) != 0 and dx == 0:       # A: esquerda
                dx = 255
                dy = 0
            elif (t & 4) != 0 and dy == 0:       # S: desce
                dx = 0
                dy = 1
            elif (t & 8) != 0 and dx == 0:       # D: direita
                dx = 1
                dy = 0
        x = x + dx
        y = y + dy
        if ((x | y) & 240) != 0:         # fora de 0..15: bateu na parede
            vivo = 0
        else:
            out(3, x)
            out(5, y)
            out(6, PXD)                  # a casa da frente já está acesa?
            if inp(1) != 0:
                vivo = 0
            else:
                out(6, PND)
                out(6, MBS)
                pontos += 1
                out(1, pontos)

    out(3, 0)                            # fim de jogo: um X sobre a tela
    out(5, 0)
    out(2, 15)
    out(4, 15)
    out(6, DRW)
    out(3, 15)
    out(2, 0)
    out(6, DRW)
    out(6, MBS)
    while (inp(2) & 48) == 0:            # espera T (bit 4) ou Y (bit 5)
        pass
