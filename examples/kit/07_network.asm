; Network | Modo indireto OUT 6, switch desligado.
; OUT 1 = 165, OUT 2 = 90
    LDI R1, 133         ; 0x85 com máscara 0x7F vira endereço 5
    OUT 6, R1
    LDI R2, 0xA5
    STRX R2, [R0]       ; em modo OUT 6, R0 não escolhe o endereço
    LODX R3, [R0]
    LOD R4, [5]         ; confirme também pela leitura direta
    LDI R5, 0xFF
    XOR R4, R5, R6      ; inverta os 8 bits de 0xA5
    OUT 1, R3
    OUT 2, R6
    HLT
