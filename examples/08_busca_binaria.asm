; Exemplo 08: Busca binária numa tabela ordenada de 16 bytes (selecione a variante Network!)
; Entrada: IN 1 = valor procurado (0..127). Saída: OUT 1 = índice (0..15), ou 255 se não achou.
; A tabela fica em RAM[0..15]. Na variante Network, OUT 6 define o índice e LODX lê RAM[índice]
; (no modo padrão o campo [R0] é ignorado).
; Não há deslocamento nem comparação direta: "a < b" é SUB a, b e olhar o PF (vale para valores
; abaixo de 128, porque o 9º bit do SUB é sempre 1 na WWPU); ZF indica igualdade.
;
; Registradores: R1 = baixo, R2 = alto, R4 = meio, R5 = 2, R6 = valor da tabela, R7 = procurado.

    ; --- tabela ordenada ---
    LDI R1, 3
    STR R1, [0]
    LDI R1, 8
    STR R1, [1]
    LDI R1, 12
    STR R1, [2]
    LDI R1, 19
    STR R1, [3]
    LDI R1, 25
    STR R1, [4]
    LDI R1, 31
    STR R1, [5]
    LDI R1, 37
    STR R1, [6]
    LDI R1, 44
    STR R1, [7]
    LDI R1, 50
    STR R1, [8]
    LDI R1, 58
    STR R1, [9]
    LDI R1, 63
    STR R1, [10]
    LDI R1, 71
    STR R1, [11]
    LDI R1, 77
    STR R1, [12]
    LDI R1, 85
    STR R1, [13]
    LDI R1, 92
    STR R1, [14]
    LDI R1, 100
    STR R1, [15]

    IN 1, R7            ; R7 = valor procurado
    LDI R1, 0           ; baixo = 0
    LDI R2, 15          ; alto = 15
    LDI R5, 2

busca:
    SUB R2, R1, R3      ; alto - baixo
    BRC PF, nao_achou   ; PF = 1: alto < baixo, acabou o intervalo
    ADD R1, R2, R3      ; R3 = baixo + alto
    LDI R4, 0           ; meio = R3 / 2, subtraindo 2 até sobrar menos que 2
metade:
    SUB R3, R5, R6      ; R3 - 2
    BRC PF, tem_meio    ; R3 < 2: terminou a divisão
    SUI R3, 2
    ADI R4, 1
    JMP metade
tem_meio:
    OUT 6, R4           ; índice para o LODX
    LODX R6, [R0]       ; R6 = tabela[meio]
    SUB R6, R7, R3      ; tabela[meio] - procurado
    BRC ZF, achou
    BRC PF, para_cima   ; tabela[meio] < procurado: continua na metade de cima
    SUI R4, 1           ; tabela[meio] > procurado: alto = meio - 1
    MOV R4, R2
    JMP busca
para_cima:
    ADI R4, 1           ; baixo = meio + 1
    MOV R4, R1
    JMP busca

achou:
    OUT 1, R4           ; índice encontrado
    HLT
nao_achou:
    LDI R6, 255
    OUT 1, R6           ; 255 = não achou
    HLT
