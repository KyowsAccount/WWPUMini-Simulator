; Exemplo 03: Loop com BRC (soma de 1 a 10 = 55)
; Ao final: R1 = 0, R2 = 55 (0x37), RAM[0] = 55 e OUT 1 = 55.

    LDI R1, 10          ; contador decrescente
    LDI R2, 0           ; acumulador
soma:
    ADD R2, R1, R2
    SUI R1, 1           ; atualiza ZF quando R1 chega a 0
    BRC NZF, soma
    STR R2, [0]
    OUT R2, 1
    HLT
