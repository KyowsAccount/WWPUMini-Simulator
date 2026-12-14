; Normal | OUT 1 = 55, OUT 2 = 89
; A cada volta, (a, b) passa a valer (b, a+b).
    LDI R1, 0           ; F(0)
    LDI R2, 1           ; F(1)
    LDI R3, 10
proximo:
    ADD R1, R2, R4
    MOV R2, R1
    MOV R4, R2
    SUI R3, 1
    BRC NZF, proximo
    OUT 1, R1           ; F(10)
    OUT 2, R2           ; F(11)
    HLT
