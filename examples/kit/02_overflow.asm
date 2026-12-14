; Normal | OUT 1 = 44, OUT 2 = 255
; A soma 300 ultrapassa o limite de 8 bits.
    LDI R1, 200
    LDI R2, 100
    ADD R1, R2, R3      ; 300 mod 256 = 44
    OUT 1, R3
    CFG SafeMode
    ADD R1, R2, R4      ; SafeMode limita a escrita a 255
    OUT 2, R4
    CFG 0
    HLT
