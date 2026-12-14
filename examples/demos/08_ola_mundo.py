# Hello, World! na WWPU Mini | variante GPU
# print("texto") mostra no display de caracteres; print(numero) mostra no display de numero (abaixo da tela).
# line() e pixel() desenham no buffer de video e show() puxa o desenho para a tela de lampadas.
print("Hello, World!")
line(0, 0, 15, 0)        # moldura
line(15, 0, 15, 15)
line(15, 15, 0, 15)
line(0, 15, 0, 0)
line(0, 0, 15, 15)       # as duas diagonais
line(15, 0, 0, 15)
show()
for i in range(1, 8):
    print(i * i)         # o display de numero termina em 49
