; Normal | OUT 1 = 44, OUT 2 = 255
; A soma 300 ultrapassa o limite de 8 bits.
    LDI R1, 200
    LDI R2, 100
    ADD R1, R2, R3      ; 300 mod 256 = 44
    OUT R3, 1
    CFG SafeMode, 1
    ADD R1, R2, R4      ; SafeMode limita a escrita a 255
    OUT R4, 2
    CFG SafeMode, 0
    HLT
