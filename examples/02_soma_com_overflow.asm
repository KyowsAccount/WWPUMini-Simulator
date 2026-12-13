; Exemplo 02: Soma com overflow (9o bit OF, PF e SafeMode)
; Demonstra as definições de flags da WWPU Mini (Tabela 3 do relatório).

    ; 1) 127 + 1 = 128 -> OF=0 (não é overflow com sinal!), PF=1, ZF=0
    LDI R1, 127
    LDI R2, 1
    ADD R1, R2, R3
    STR R3, [0]

    ; 2) 255 + 1 = 0 (wrap mod 256) -> OF=1, PF=0, ZF=1
    LDI R1, 255
    LDI R2, 1
    ADD R1, R2, R4
    STR R4, [1]

    ; 3) 250 + 10 = 4 (sem SafeMode) -> OF=1, PF=0, ZF=0
    LDI R1, 250
    LDI R2, 10
    ADD R1, R2, R5
    STR R5, [2]

    ; 4) 250 + 10 com SafeMode = 255 (saturação em 8 bits)
    CFG SafeMode        ; o CFG é um imediato: este bit liga o SafeMode (CFG 0 desligaria)
    ADD R1, R2, R6
    STR R6, [3]
    HLT
