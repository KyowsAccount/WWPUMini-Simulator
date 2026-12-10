; Exemplo 07: Acesso indireto à RAM na variante Network (selecione a variante Network!)
; No modo padrão (Port6), OUT 6 define o endereço indireto para STRX e LODX.

    LDI R1, 10          ; endereço 10
    OUT R1, 6
    LDI R2, 21
    STRX R2, [R0]       ; RAM[10] = 21

    LDI R1, 11          ; endereço 11
    OUT R1, 6
    LDI R2, 34
    STRX R2, [R0]       ; RAM[11] = 34

    LDI R1, 10
    OUT R1, 6
    LODX R3, [R0]       ; R3 = 21

    LDI R1, 11
    OUT R1, 6
    LODX R4, [R0]       ; R4 = 34

    ADD R3, R4, R5      ; R5 = 55
    HLT
