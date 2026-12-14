; Exemplo 06: Demonstração da GPU 4BAGP (selecione a variante GPU!)
; Desenha uma diagonal (DRW), um ponto extra (PND), transfere buffer->tela (MBS) e consulta PXD em IN 1.
.define CMD_DRW 1
.define CMD_MBS 4
.define CMD_PXD 11
.define CMD_PND 14

    ; Linha diagonal de (0,0) a (15,15) no Buffer de Vídeo
    LDI R1, 0
    OUT 3, R1           ; x0 = 0
    OUT 5, R1           ; y0 = 0
    LDI R2, 15
    OUT 2, R2           ; x1 = 15
    OUT 4, R2           ; y1 = 15
    LDI R3, CMD_DRW
    OUT 6, R3

    ; Ponto isolado (2,10) no Buffer de Vídeo
    LDI R1, 2
    OUT 3, R1           ; x0 = 2
    LDI R2, 10
    OUT 5, R2           ; y0 = 10
    LDI R3, CMD_PND
    OUT 6, R3

    ; Transfere Buffer de Vídeo -> Tela principal
    LDI R3, CMD_MBS
    OUT 6, R3

    ; Lê pixel (2,10) do buffer com PXD -> resultado 1 entra em IN 1
    LDI R3, CMD_PXD
    OUT 6, R3
    IN  1, R6
    HLT
