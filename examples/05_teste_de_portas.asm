; Exemplo 05: Teste de portas IN 1..2 e OUT 1..3
; Defina IN 1 e IN 2 no painel Portas (ou use o teclado em IN 2).
; R1 e R2 são preenchidos propositalmente para confirmar que a porta vem do campo imediato da instrução.

    LDI R1, 99
    LDI R2, 77
    IN  1, R3           ; R3 = entrada[1]
    IN  2, R4           ; R4 = entrada[2]
    ADD R3, R4, R5      ; R5 = IN1 + IN2
    XOR R3, R4, R6      ; R6 = IN1 ^ IN2
    OUT 1, R3           ; OUT1 = eco de IN1 (bancos separados)
    OUT 2, R5           ; OUT2 = soma
    OUT 3, R6           ; OUT3 = xor
    HLT
