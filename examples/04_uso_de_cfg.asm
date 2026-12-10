; Exemplo 04: Uso dos modos de configuração (CFG)
; Exercita ZeroReg, FlagsLock, RomMode e IgnoreJMPs.

    ; 1) ZeroReg preserva o byte guardado em R0 (R1=0 durante ZeroReg, R2=9 depois)
    LDI R0, 9
    CFG ZeroReg, 1
    MOV R0, R1
    CFG ZeroReg, 0
    MOV R0, R2

    ; 2) FlagsLock congela OF=1 e ZF=1 mesmo após nova conta na ALU
    LDI R3, 255
    ADI R3, 1           ; R3 = 0, OF=1, ZF=1
    CFG FlagsLock, 1
    LDI R4, 10
    ADI R4, 20          ; R4 = 30, flags guardados permanecem OF=1 e ZF=1

    ; 3) RomMode protege RAM[5] contra sobrescrita
    LDI R5, 77
    STR R5, [5]
    CFG RomMode, 1
    LDI R5, 99
    STR R5, [5]         ; escrita ignorada
    LOD R6, [5]         ; R6 = 77
    CFG RomMode, 0

    ; 4) IgnoreJMPs impede o salto condicional/incondicional
    CFG IgnoreJMPs, 1
    JMP ignorado
    LDI R7, 42
ignorado:
    CFG IgnoreJMPs, 0
    HLT
