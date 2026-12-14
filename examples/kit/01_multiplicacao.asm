; Normal | OUT 1 = 42, OUT 2 = 0
; Some 7 seis vezes. Guarde o produto na primeira posição da RAM.
    LDI R1, 7
    LDI R2, 6
    LDI R3, 0
repetir:
    ADD R3, R1, R3
    SUI R2, 1
    BRC NZF, repetir    ; repita enquanto o contador for diferente de zero
    STR R3, [0]
    LOD R4, [0]
    OUT 1, R4
    OUT 2, R2
    HLT
