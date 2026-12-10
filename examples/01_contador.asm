; Exemplo 01: Contador crescente de 0 até 10
; Envia cada passo para a porta OUT 1 e termina com R1 = 10 e OUT 1 = 10.
.define LIMITE 10

    LDI R1, 0
    LDI R2, LIMITE
loop:
    OUT R1, 1
    ADI R1, 1
    SUB R2, R1, R3      ; R3 = LIMITE - R1 (ZF=1 quando R1 == 10)
    BRC NZF, loop
    OUT R1, 1           ; envia valor final (10)
    HLT
