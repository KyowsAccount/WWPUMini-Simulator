; Teste do teclado | GPU | cada tecla acende uma lâmpada
; Marque "Teclado -> IN 2", clique fora do editor e aperte W A S D T Y J K (pode apertar várias juntas).
; IN 2 tem um bit por tecla: W=bit 0, A=bit 1, S=bit 2, D=bit 3, T=bit 4, Y=bit 5, J=bit 6, K=bit 7.
; As lâmpadas formam dois blocos: W/A/S/D como as setas do teclado, T/Y/J/K em um quadrado 2 x 2.
; OUT 1 repete o valor lido (em binário, na aba Portas, dá para ver os bits). Clock bom: ~200 Hz.
.define CMD_MBS 4
.define CMD_CSB 7
.define CMD_PND 14

    LDI R5, CMD_PND
    LDI R6, CMD_CSB
    LDI R7, CMD_MBS
quadro:
    IN 2, R1            ; teclas apertadas agora
    OUT 1, R1
    OUT 6, R6           ; limpa o buffer

    LDI R2, 1           ; W (bit 0) -> pixel (4, 2)
    AND R1, R2, R3
    BRC ZF, sem_w
    LDI R4, 4
    OUT 3, R4
    LDI R4, 2
    OUT 5, R4
    OUT 6, R5
sem_w:
    LDI R2, 2           ; A (bit 1) -> (3, 3)
    AND R1, R2, R3
    BRC ZF, sem_a
    LDI R4, 3
    OUT 3, R4
    LDI R4, 3
    OUT 5, R4
    OUT 6, R5
sem_a:
    LDI R2, 4           ; S (bit 2) -> (4, 3)
    AND R1, R2, R3
    BRC ZF, sem_s
    LDI R4, 4
    OUT 3, R4
    LDI R4, 3
    OUT 5, R4
    OUT 6, R5
sem_s:
    LDI R2, 8           ; D (bit 3) -> (5, 3)
    AND R1, R2, R3
    BRC ZF, sem_d
    LDI R4, 5
    OUT 3, R4
    LDI R4, 3
    OUT 5, R4
    OUT 6, R5
sem_d:
    LDI R2, 16          ; T (bit 4) -> (10, 2)
    AND R1, R2, R3
    BRC ZF, sem_t
    LDI R4, 10
    OUT 3, R4
    LDI R4, 2
    OUT 5, R4
    OUT 6, R5
sem_t:
    LDI R2, 32          ; Y (bit 5) -> (11, 2)
    AND R1, R2, R3
    BRC ZF, sem_y
    LDI R4, 11
    OUT 3, R4
    LDI R4, 2
    OUT 5, R4
    OUT 6, R5
sem_y:
    LDI R2, 64          ; J (bit 6) -> (10, 3)
    AND R1, R2, R3
    BRC ZF, sem_j
    LDI R4, 10
    OUT 3, R4
    LDI R4, 3
    OUT 5, R4
    OUT 6, R5
sem_j:
    LDI R2, 128         ; K (bit 7) -> (11, 3)
    AND R1, R2, R3
    BRC ZF, sem_k
    LDI R4, 11
    OUT 3, R4
    LDI R4, 3
    OUT 5, R4
    OUT 6, R5
sem_k:
    OUT 6, R7           ; mostra
    JMP quadro
