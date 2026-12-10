; Exemplo 08: Variante Network + Switch Virtual em Loopback (M6)
; Ative Variante = Network, "Switch virtual" e "Loopback (Nó 0 → Nó 0)" na aba Portas & Perif.
; OUT 2 = nó destino (0), OUT 1 = envia dado, IN 2 = status RX, IN 1 = lê/consome dado RX.
; OUT 6 permanece livre para endereçamento indireto de STRX/LODX.

    LDI R1, 0           ; destino = Nó 0 (loopback)
    OUT R1, 2
    LDI R2, 42
    LDI R3, 5           ; endereço indireto RAM[5]
    OUT R3, 6
    STRX R2, [R0]       ; RAM[5] = 42
    LODX R4, [R0]       ; R4 = 42
    OUT R4, 1           ; transmite 42 para Nó 0

espera_rx:
    IN  R5, 2           ; status RX (bit 0 = pronto)
    AND R5, R5, R5
    BRC ZF, espera_rx

    IN  R6, 1           ; lê 42 da fila RX
    ADI R6, 8           ; R6 = 50
    LDI R3, 6
    OUT R3, 6
    STRX R6, [R0]       ; RAM[6] = 50
    HLT
