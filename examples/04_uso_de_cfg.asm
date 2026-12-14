; Exemplo 04: Uso dos modos de configuração (CFG)
; O CFG é um imediato de 8 bits: cada bit liga um modo, e cada CFG SUBSTITUI todos os modos de uma vez.
; Aqui: vários modos juntos (ZeroReg|SafeMode), ZeroReg, FlagsLock, RomMode e IgnoreJMPs. CFG 0 desliga todos.

    ; 0) Dois modos num único CFG: ZeroReg e SafeMode (bits 0 e 6 = valor 0x41)
    CFG ZeroReg|SafeMode
    LDI R3, 250
    ADI R3, 10          ; SafeMode satura em 255 (sem ele daria 4)
    STR R3, [9]         ; RAM[9] = 255
    CFG 0               ; CFG 0 desliga todos os modos

    ; 1) ZeroReg preserva o byte guardado em R0 (R1=0 durante ZeroReg, R2=9 depois)
    LDI R0, 9
    CFG ZeroReg
    MOV R0, R1
    CFG 0
    MOV R0, R2

    ; 2) FlagsLock congela OF=1 e ZF=1 mesmo após nova conta na ALU
    LDI R3, 255
    ADI R3, 1           ; R3 = 0, OF=1, ZF=1
    CFG FlagsLock
    LDI R4, 10
    ADI R4, 20          ; R4 = 30, flags guardados permanecem OF=1 e ZF=1

    ; 3) RomMode protege RAM[5] contra sobrescrita (este CFG substitui o anterior: FlagsLock desliga)
    LDI R5, 77
    STR R5, [5]
    CFG RomMode
    LDI R5, 99
    STR R5, [5]         ; escrita ignorada
    LOD R6, [5]         ; R6 = 77
    CFG 0

    ; 4) IgnoreJMPs impede o salto condicional/incondicional
    CFG IgnoreJMPs
    JMP ignorado
    LDI R7, 42
ignorado:
    CFG 0
    HLT
