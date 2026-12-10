; Exemplo 05: Teste de portas IN 1..2 e OUT 1..3
; Defina IN 1 e IN 2 no painel Portas (ou use o teclado em IN 2).
; R1 e R2 são preenchidos propositalmente para confirmar que a porta vem do campo imediato da instrução.

    LDI R1, 99
    LDI R2, 77
    IN  R3, 1           ; R3 = entrada[1]
    IN  R4, 2           ; R4 = entrada[2]
    ADD R3, R4, R5      ; R5 = IN1 + IN2
    XOR R3, R4, R6      ; R6 = IN1 ^ IN2
    OUT R3, 1           ; OUT1 = eco de IN1 (bancos separados)
    OUT R5, 2           ; OUT2 = soma
    OUT R6, 3           ; OUT3 = xor
    HLT
