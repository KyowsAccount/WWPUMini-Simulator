; GPU | OUT 1 = 32 pixels acesos, OUT 2 = 224 apagados
; O X ocupa as duas diagonais da tela 16 x 16.
.define CMD_DRW 1
.define CMD_MBS 4
.define CMD_PXD 11

    LDI R1, 0
    LDI R2, 15
    OUT R1, 3           ; x0 = 0
    OUT R1, 5           ; y0 = 0
    OUT R2, 2           ; x1 = 15
    OUT R2, 4           ; y1 = 15
    LDI R3, CMD_DRW
    OUT R3, 6           ; diagonal de (0,0) a (15,15)
    OUT R2, 3           ; x0 = 15
    OUT R1, 2           ; x1 = 0
    OUT R3, 6           ; diagonal de (15,0) a (0,15)
    LDI R3, CMD_MBS
    OUT R3, 6           ; copie o buffer para a tela

    LDI R3, CMD_PXD
    LDI R4, 0           ; acesos
    LDI R5, 0           ; apagados
    LDI R7, 1
    LDI R2, 15          ; y
linha:
    OUT R2, 5
    LDI R1, 15          ; x
coluna:
    OUT R1, 3
    OUT R3, 6           ; consulte (x,y) no buffer
    IN R6, 1
    ADD R4, R6, R4
    XOR R6, R7, R6      ; troque 0 e 1
    ADD R5, R6, R5
    SUI R1, 1
    BRC NOF, coluna     ; 0 - 1 ativa OF e encerra a linha
    SUI R2, 1
    BRC NOF, linha
    OUT R4, 1
    OUT R5, 2           ; a contagem já terminou, x1 pode mudar
    HLT
