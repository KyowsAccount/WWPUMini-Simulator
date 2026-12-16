; Demo 02 | GPU | Bolinha quicando (animação sem fim)
; A cada quadro: limpa o buffer, acende a bolinha, mostra na tela e anda uma casa na diagonal.
; Nas paredes (x ou y = 0 ou 15) ela inverte a direção (dx = 0 - dx). OUT 1 conta as batidas.
; Dica: GPU + "Executar" + clock de ~100 Hz (o padrão de 0,14 Hz é lento demais para ver o movimento).
.define CMD_DRW 1
.define CMD_MBS 4
.define CMD_CSB 7
.define CMD_PND 14

    LDI R1, 2           ; x
    LDI R2, 5           ; y
    LDI R3, 1           ; dx = +1 (255 = -1)
    LDI R4, 1           ; dy = +1
    LDI R7, 0           ; batidas
quadro:
    LDI R5, CMD_CSB
    OUT 6, R5           ; limpa o buffer de vídeo
    OUT 3, R1
    OUT 5, R2
    LDI R5, CMD_PND
    OUT 6, R5           ; acende a bolinha em (x, y)
    LDI R5, CMD_MBS
    OUT 6, R5           ; mostra na tela

    ADD R1, R3, R1      ; x = x + dx
    ADI R1, 0           ; atualiza ZF com x
    BRC ZF, bate_x      ; x == 0
    MOV R1, R5
    SUI R5, 15
    BRC NZF, move_y     ; x != 15
bate_x:
    LDI R6, 0
    SUB R6, R3, R3      ; dx = 0 - dx
    ADI R7, 1
    OUT 1, R7
move_y:
    ADD R2, R4, R2      ; y = y + dy
    ADI R2, 0
    BRC ZF, bate_y      ; y == 0
    MOV R2, R5
    SUI R5, 15
    BRC NZF, quadro     ; y != 15
bate_y:
    LDI R6, 0
    SUB R6, R4, R4      ; dy = 0 - dy
    ADI R7, 1
    OUT 1, R7
    JMP quadro
