; Normal | Após carregar, ajuste IN 1 = 20 e IN 2 = 7.
; OUT 1 = 27 (soma em 8 bits), OUT 2 = 19 (XOR).
    IN R1, 1
    IN R2, 2
    ADD R1, R2, R3
    XOR R1, R2, R4
    OUT R3, 1
    OUT R4, 2
    HLT
