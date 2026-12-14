; Normal | OUT 1 = 41, OUT 2 = 42
; Clique em Até HLT/BP. A CPU deve parar no ciclo 1.
    CFG Debug
    LDI R1, 41          ; primeiro F10
    CFG 0        ; segundo F10
    OUT 1, R1           ; agora clique em Até HLT/BP de novo
    ADI R1, 1
    OUT 2, R1
    HLT
