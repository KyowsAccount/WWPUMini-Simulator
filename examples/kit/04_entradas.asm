; Normal | Após carregar, ajuste IN 1 = 20 e IN 2 = 7.
; OUT 1 = 27 (soma em 8 bits), OUT 2 = 19 (XOR).
    IN 1, R1
    IN 2, R2
    ADD R1, R2, R3
    XOR R1, R2, R4
    OUT 1, R3
    OUT 2, R4
    HLT
