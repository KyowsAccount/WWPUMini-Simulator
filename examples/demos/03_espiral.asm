; Demo 03 | GPU | Espiral de verdade, desenhada pixel a pixel
; Anda um pixel por vez e vira à direita quando a próxima casa está fora da tela, já acesa, ou quando a casa
; seguinte a ela está acesa (isso deixa um vão de 1 pixel entre os braços da espiral). Consulta o buffer com PXD.
; Se mesmo depois de virar não há caminho, terminou: HLT. Dá para acompanhar o desenho crescer em "Executar".
; Virar à direita: (dx, dy) passa a ser (0 - dy, dx). Fora da tela: (x OR y) AND 0xF0 != 0.
.define CMD_PND 14
.define CMD_MBS 4
.define CMD_PXD 11

    LDI R1, 0           ; x
    LDI R2, 0           ; y
    LDI R3, 1           ; dx
    LDI R4, 0           ; dy
passo:
    OUT 3, R1
    OUT 5, R2
    LDI R7, CMD_PND
    OUT 6, R7           ; acende (x, y)
    LDI R7, CMD_MBS
    OUT 6, R7           ; mostra
    LDI R7, 0           ; já virou neste passo?
tenta:
    ADD R1, R3, R1      ; olha a próxima casa
    ADD R2, R4, R2
    OR R1, R2, R5
    LDI R6, 0xF0
    AND R5, R6, R5      ; x ou y fora de 0..15?
    BRC NZF, bloqueado
    OUT 3, R1
    OUT 5, R2
    LDI R5, CMD_PXD
    OUT 6, R5
    IN 1, R5
    ADI R5, 0
    BRC NZF, bloqueado  ; a próxima já está acesa
    ADD R1, R3, R1      ; olha também a casa depois dela
    ADD R2, R4, R2
    OR R1, R2, R5
    AND R5, R6, R5
    BRC NZF, livre      ; fora da tela: nada a conferir
    OUT 3, R1
    OUT 5, R2
    LDI R5, CMD_PXD
    OUT 6, R5
    IN 1, R5
    ADI R5, 0
    BRC NZF, folga      ; acesa: deixa um vão entre os braços
livre:
    SUB R1, R3, R1      ; volta para a próxima casa
    SUB R2, R4, R2
    JMP passo           ; e anda até ela
folga:
    SUB R1, R3, R1
    SUB R2, R4, R2
bloqueado:
    SUB R1, R3, R1      ; volta para a casa atual
    SUB R2, R4, R2
    ADI R7, 0
    BRC NZF, fim        ; já tinha virado e continua preso
    LDI R7, 1
    MOV R3, R5          ; vira à direita
    LDI R6, 0
    SUB R6, R4, R3      ; dx = 0 - dy
    MOV R5, R4          ; dy = dx antigo
    JMP tenta
fim:
    HLT
