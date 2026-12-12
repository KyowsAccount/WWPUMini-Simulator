# HANDOFF — Ciclo de melhoria (dez/2026)

## Ficha aprovada pelo ZeroFlagged (12/12/2026)
- **Objetivo:** auditar contra a especificação do autor, corrigir fidelidade (teste vermelho antes), melhorar o uso, dar visual próprio (estilo BatPU-2) e separar melhor núcleo e UI. Tipo: programação + app desktop. Escrita humana: não.
- **Agentes:** Sonnet 5.5 executa. `advisor` (Opus, só leitura) antes da troca de codificação / separação núcleo-UI e na auditoria final. `pesquisa` (Haiku) para buscas e resumo de testes.
- **Skills:** `architect`; `tdd-bugfix` (+ `blast-radius` na troca da codificação, `systematic-debugging` no bug de tela); `ponytail`; `unslop` (+ `design:accessibility-review` no fim); `mattpocock-skills:code-review` por etapa; `superpowers:verification-before-completion`.
- **Plugins autorizados:** Context7, Parallel, Firecrawl, Graphify (índice em `cda01c3`, 2 commits atrás).
- **Pronto quando:** toda a especificação do autor tem teste passando; build 0 avisos e testes verdes; app sem corte em 1024×768, 1280×720, 1366×768 e 1920×1080; o que não dá para testar aqui listado com passo a passo.

## Decisões do autor (12/12/2026) — normativas; onde divergirem, SPEC.md está desatualizado
1. Palavra de 16 bits (bit 0 = LSB): opcode [4:0]; A/porta/flag [7:5]; B [10:8]; escrita [13:11]; imediato, alvo do PC ou endereço da RAM [15:8].
2. BRC: 1=PF, 2=NF, 3=ZF, 4=!ZF, 5=!OF, 6=OF (0 e 7 nunca desviam).
3. NF = MSB AND NOT 9º bit.
4. 9º bit sempre ligado em SUB, SUI, NAND, NOR e XNOR (no ADD/ADI continua o carry real).
5. ZeroReg desligado: R0 captura todo resultado escrito no banco de registradores. Ligado: R0 bloqueado (não lê nem escreve).
6. Assembly na ordem dos campos, de baixo para cima: `OUT io regB`, `BRC flag addr`, `JMP addr`.
7. Rede: vale o documento oficial (saída 1 controle, 2 dado, 3 IP, 6 índice; entrada 1 usuário, 2 rede; 255 na saída 1 limpa entradas; mensagem até 16 bytes terminada em 250).
8. RAM: 128 endereços = 7 bits.

## Estado
- **Verificado:** build 0 erros e 0 avisos; 209/209 testes; app abre em tela virtual e a janela continua cortada em 4 resoluções.
- **Ambiente:** .NET 8 em `/root/.dotnet` e Godot 4.7.2 mono no scratchpad (fora do repositório). Rodar com `PATH=$PATH:/root/.dotnet DOTNET_ROOT=/root/.dotnet`.
- **Etapa 1 (Auditoria):** entregue em `docs/AUDITORIA_INICIAL.md`. Aguardando respostas P1–P9 e o ok do autor.
- **Próximo:** etapa 2 (Fidelidade), começando pela tela que não cabe, em commit pequeno à parte.
