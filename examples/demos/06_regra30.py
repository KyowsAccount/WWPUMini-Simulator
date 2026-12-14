# Demo 06 | GPU | Autômato celular "Regra 30" de Wolfram, uma geração por linha da tela
# São 16 células por linha, guardadas em dois bytes (lo = células 0..7, hi = células 8..15), com as pontas ligadas.
# Cada célula nova = vizinha da esquerda XOR (ela OU vizinha da direita). Todas as 16 contas saem de uma vez
# com operações bit a bit. Começa com uma única célula acesa no meio e o caos aparece sozinho.
PND = 14
MBS = 4

lo = 0
hi = 1                                   # célula 8 acesa

for y in range(16):
    a = lo
    b = hi
    for x in range(8):                   # desenha as células 0..7 da linha y
        if a & 1:
            out(3, x)
            out(5, y)
            out(6, PND)
        a = a >> 1
    for x in range(8):                   # e as células 8..15
        if b & 1:
            out(3, x + 8)
            out(5, y)
            out(6, PND)
        b = b >> 1
    out(6, MBS)                          # mostra a linha pronta

    esq_lo = (lo << 1) | (hi >> 7)       # vizinha da esquerda de cada célula
    esq_hi = (hi << 1) | (lo >> 7)
    dir_lo = (lo >> 1) | (hi << 7)       # vizinha da direita
    dir_hi = (hi >> 1) | (lo << 7)
    novo_lo = esq_lo ^ (lo | dir_lo)
    novo_hi = esq_hi ^ (hi | dir_hi)
    lo = novo_lo
    hi = novo_hi
