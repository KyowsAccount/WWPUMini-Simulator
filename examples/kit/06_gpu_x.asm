; GPU | OUT 1 = 32 pixels acesos, OUT 2 = 224 apagados
; O X ocupa as duas diagonais da tela 16 x 16.
.define CMD_DRW 1
.define CMD_MBS 4
.define CMD_PXD 11

    LDI R1, 0
    LDI R2, 15
    OUT 3, R1           ; x0 = 0
    OUT 5, R1           ; y0 = 0
    OUT 2, R2           ; x1 = 15
    OUT 4, R2           ; y1 = 15
    LDI R3, CMD_DRW
    OUT 6, R3           ; diagonal de (0,0) a (15,15)
    OUT 3, R2           ; x0 = 15
    OUT 2, R1           ; x1 = 0
    OUT 6, R3           ; diagonal de (15,0) a (0,15)
    LDI R3, CMD_MBS
    OUT 6, R3           ; copie o buffer para a tela

    LDI R3, CMD_PXD
    LDI R4, 0           ; acesos
    LDI R5, 0           ; apagados
    LDI R7, 1
    LDI R2, 16          ; contador de linhas (a GPU usa só 4 bits: 16, 15, ..., 1 visitam y = 0, 15, ..., 1)
linha:
    OUT 5, R2
    LDI R1, 16          ; contador de colunas, mesma ideia
coluna:
    OUT 3, R1
    OUT 6, R3           ; consulte (x,y) no buffer
    IN 1, R6
    ADD R4, R6, R4
    XOR R6, R7, R6      ; troque 0 e 1
    ADD R5, R6, R5
    SUI R1, 1
    BRC NZF, coluna     ; SUB/SUI deixam OF sempre ligado: o fim do laço vem de ZF
    SUI R2, 1
    BRC NZF, linha
    OUT 1, R4
    OUT 2, R5           ; a contagem já terminou, x1 pode mudar
    HLT
