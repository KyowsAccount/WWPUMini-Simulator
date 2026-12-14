; Normal | OUT 1 = 41, OUT 2 = 42
; Clique em Até HLT/BP. A CPU deve parar no ciclo 1.
    CFG Debug, 1
    LDI R1, 41          ; primeiro F10
    CFG Debug, 0        ; segundo F10
    OUT R1, 1           ; agora clique em Até HLT/BP de novo
    ADI R1, 1
    OUT R1, 2
    HLT
