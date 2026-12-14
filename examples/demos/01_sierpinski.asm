; Demo 01 | GPU | Triângulo de Sierpinski, uma linha da tela por vez
; Um pixel (x, y) acende quando x AND y == 0. Com isso, 256 testes simples desenham um fractal.
; Dica: escolha a variante GPU e clique em "Executar"; use o clock alto (~200 Hz) para ver a tela crescer linha por linha.
.define CMD_PND 14
.define CMD_MBS 4

    LDI R5, CMD_PND
    LDI R6, 16          ; quando x ou y chega a 16, o bit 4 liga: fim da linha ou da tela
    LDI R7, CMD_MBS
    LDI R2, 0           ; y
linha:
    OUT 5, R2           ; y0
    LDI R1, 0           ; x
coluna:
    AND R1, R2, R3      ; x AND y
    BRC NZF, pula       ; diferente de zero: pixel apagado
    OUT 3, R1           ; x0
    OUT 6, R5           ; PND: acende (x, y) no buffer de vídeo
pula:
    ADI R1, 1
    AND R1, R6, R3      ; chegou em 16?
    BRC ZF, coluna
    OUT 6, R7           ; MBS: mostra a linha pronta
    ADI R2, 1
    AND R2, R6, R3
    BRC ZF, linha
    HLT
