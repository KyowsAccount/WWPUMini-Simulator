; Exemplo 06: Demonstração da GPU 4BAGP (selecione a variante GPU!)
; Desenha uma diagonal (DRW), um ponto extra (PND), transfere buffer->tela (MBS) e consulta PXD em IN 1.
.define CMD_DRW 1
.define CMD_MBS 4
.define CMD_PXD 11
.define CMD_PND 14

    ; Linha diagonal de (0,0) a (15,15) no Buffer de Vídeo
    LDI R1, 0
    OUT R1, 3           ; x0 = 0
    OUT R1, 5           ; y0 = 0
    LDI R2, 15
    OUT R2, 2           ; x1 = 15
    OUT R2, 4           ; y1 = 15
    LDI R3, CMD_DRW
    OUT R3, 6

    ; Ponto isolado (2,10) no Buffer de Vídeo
    LDI R1, 2
    OUT R1, 3           ; x0 = 2
    LDI R2, 10
    OUT R2, 5           ; y0 = 10
    LDI R3, CMD_PND
    OUT R3, 6

    ; Transfere Buffer de Vídeo -> Tela principal
    LDI R3, CMD_MBS
    OUT R3, 6

    ; Lê pixel (2,10) do buffer com PXD -> resultado 1 entra em IN 1
    LDI R3, CMD_PXD
    OUT R3, 6
    IN  R6, 1
    HLT
