# HANDOFF — Ciclo de melhoria (dez/2026)

## Ficha aprovada pelo ZeroFlagged (12/12/2026)
- **Objetivo:** auditar contra a especificação do autor, corrigir fidelidade (teste vermelho antes), melhorar o uso, dar visual próprio (estilo BatPU-2) e separar melhor núcleo e UI. Tipo: programação + app desktop. Escrita humana: não.
- **Agentes:** Sonnet 5.5 executa. `advisor` (Opus, só leitura) antes da separação núcleo-UI e na auditoria final (já consultado na troca de codificação). `pesquisa` (Haiku) para buscas e resumo de testes.
- **Skills:** `architect`; `tdd-bugfix` (+ `blast-radius`, `systematic-debugging`); `ponytail`; `unslop` (+ `design:accessibility-review` no fim); `mattpocock-skills:code-review` por etapa; `superpowers:verification-before-completion`.
- **Plugins autorizados:** Context7, Parallel, Firecrawl, Graphify (índice em `cda01c3`, desatualizado).
- **Pronto quando:** toda a especificação do autor tem teste passando; build 0 avisos e testes verdes; app sem corte em 1024×768, 1280×720, 1366×768 e 1920×1080; o que não dá para testar aqui listado com passo a passo.

## Decisões do autor (normativas; detalhe em `docs/DECISOES.md`, seção final)
Palavra de 16 bits: opcode [4:0], A/porta/flag/modo [7:5], B [10:8], escrita [13:11], imm/alvo/RAM [15:8] · BRC 1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF · NF = PF e não OF · 9º bit sempre 1 em SUB/SUI/NAND/NOR/XNOR (SafeMode satura só ADD/ADI) · R0 captura todo resultado com ZeroReg desligado · assembly na ordem dos campos (`OUT 1 7`, `BRC 3 127`) · rede oficial · RAM 7 bits · CFG modo [7:5] e estado [8]. Respostas P1–P9 da auditoria: todas as recomendações aceitas.

## Estado
- **Etapa 1 (Auditoria):** concluída (`docs/AUDITORIA_INICIAL.md`).
- **Etapa 2 (Fidelidade):** concluída. Tela cabe em 1280×720 lógicos e rola (`scripts/check_ui_min_size.gd`); BRC, NF/9º bit, R0, codificação + `Isa.FieldSpans`, sintaxe do montador, rede oficial; matriz `SpecMatrixTests` (um teste por instrução, flag e modo). Build 0 avisos; 280/280 testes.
- **Etapa 3 (Uso):** concluída. Erros do montador com coluna e "Quis dizer…?"; breakpoint na margem do editor (sincroniza com a aba PM); Ctrl+S salva (abre "Salvar" sem arquivo); tela 16×16 sempre inteira (`LampFit`); "Até HLT/BP" em laço infinito 1,9 s → 0,25 s; exemplo 08 busca binária; `scripts/ui_smoke.gd` (12 verificações). 309 testes.
- **Ambiente:** .NET 8 em `/root/.dotnet`, Godot 4.7.2 mono no scratchpad (fora do repositório). Rodar com `PATH=$PATH:/root/.dotnet DOTNET_ROOT=/root/.dotnet`. Captura de tela: Xvfb + Godot `--rendering-driver opengl3`.
- **Não testável aqui:** DPI do Windows, diálogos nativos de arquivo, teclado WASD→IN 2, áudio. Testar com o `.exe` do workflow "Release Windows".
- **Aviso:** `.hex` salvos antes desta versão (layout antigo) não valem.


- **Etapa 4a (núcleo/UI):** concluída. `SimulatorHost`, `NumberFormatter` e `ClockScale` foram para `Wwpu.Core` (testáveis sem o Godot); `RunBatch` devolve `StopReason`; `Main.cs` dividido em 4 arquivos parciais; abrir arquivo inexistente avisa no log. 370 testes, 13 verificações de interface.

## Próximo
Etapa 4b (visual): aguardando o ok do autor para a direção (auditoria visual e as 5 linhas de direção foram apresentadas). Depois, `design:accessibility-review` e verificação de contraste (texto ≥ 4,5:1, bordas ≥ 3:1). Sugestões que dependem do seu ok: montagem ao digitar, CI que roda os testes e os scripts Godot, "executar até o cursor", registradores como fileiras de 8 lâmpadas.
