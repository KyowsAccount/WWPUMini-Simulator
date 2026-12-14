"""Referência em Python 3. Cada bloco corresponde ao .asm de mesmo número."""


def conferir(nome, saida1, saida2, esperado1, esperado2):
    ok = (saida1, saida2) == (esperado1, esperado2)
    estado = "OK" if ok else "FALHA"
    print(f"{nome:17} OUT 1 = {saida1:3}   OUT 2 = {saida2:3}   {estado}")
    return not ok


def main():
    falhas = 0

    # 01. Multiplicação por adições e leitura da RAM.
    ram = bytearray(128)
    contador = 6
    while contador > 0:
        ram[0] += 7
        contador -= 1
    falhas += conferir("01 multiplicacao", ram[0], contador, 42, 0)

    # 02. Os oito bits inferiores e a saturação do SafeMode.
    soma = 200 + 100
    falhas += conferir("02 overflow", soma & 0xFF, min(255, soma), 44, 255)

    # 03. F(0) = 0, F(1) = 1.
    a, b = 0, 1
    for _ in range(10):
        a, b = b, a + b
    falhas += conferir("03 fibonacci", a, b, 55, 89)

    # 04. Os mesmos dois valores digitados em IN 1 e IN 2.
    x, y = 20, 7
    falhas += conferir("04 entradas", (x + y) & 0xFF, x ^ y, 27, 19)
    x, y = 255, 1
    falhas += conferir("04 extra", (x + y) & 0xFF, x ^ y, 0, 254)

    # 05. Valores antes e depois do incremento. Observe a pausa no WWPU.
    antes = 41
    falhas += conferir("05 debug", antes, antes + 1, 41, 42)

    # 06. As duas diagonais do X.
    acesos = 0
    for linha in range(16):
        for coluna in range(16):
            if linha == coluna or linha + coluna == 15:
                acesos += 1
    falhas += conferir("06 gpu_x", acesos, 256 - acesos, 32, 224)

    # 07. Endereço de 7 bits e inversão dos bits do dado.
    endereco = 133 & 0x7F
    ram[endereco] = 0xA5
    falhas += conferir("07 network", ram[endereco], ram[5] ^ 0xFF, 165, 90)
    return 1 if falhas else 0


if __name__ == "__main__":
    raise SystemExit(main())
