# Revisão da execução do WWPU Mini

Referência inicial `544ded0` da `main`, [SPEC](SPEC.md) §§ 1–9 e [DECISOES](DECISOES.md), em especial B6, B7, B9 e itens 6, 8, 14, 15, 22 e 24. A suíte inicial passou nos 209 testes existentes. A reprodução na cena do Godot e os testes adicionais do switch expuseram as divergências abaixo.

## Reproduções e correções

| Como reproduzir | Antes | Resultado verificado |
|---|---|---|
| Executar `CFG Debug, 1`, `LDI R1, 42`, `CFG Debug, 0`, `ADI R1, 1`, `HLT` com N=5. Repetir com Até HLT/BP. | Executar N completava os cinco ciclos. Um novo lote em Debug ainda executava uma instrução. | Ambos param no ciclo 1 e permanecem nele. Dois passos chegam ao ciclo 3 e desligam Debug. O lote seguinte chega a HLT no ciclo 5. Outro passo mantém o contador. |
| Executar `STRX R3, [R2]` e `LODX R5, [R2]` em Normal. | O inspetor inferia uso de registradores só pela codificação de instruções ignoradas. | As marcas de leitura e escrita respeitam os acessos registrados pelo `StepTrace`. |
| Abrir um `.hex` com comentário, `892A`, linha vazia e `9800`. Tentar abrir outro com `ZZZZ`. | A PM e o destaque do PC dependiam da montagem de código-fonte. | A desmontagem mantém L1 e L2 mesmo após o erro. Enter em BP na segunda palavra interrompe antes de HLT. Enter na coluna Linha leva o foco ao editor. O endereço 255 aparece como `0b11111111` na base binária. |
| Ativar eco e enviar um pacote do nó 1 ao próprio nó 1. Injetar também com destino −1 ou 256. | O eco realimentava a fila indefinidamente. A conversão antecipada para byte transformava destinos inválidos em broadcast ou nó 0. | O próprio pacote é consumido uma vez, os demais retornam ao remetente e os destinos inválidos geram descarte. O switch desligado ignora injeções. |
| Receber `0x2A` do nó 1, pressionar W, trocar para Normal, editar IN 1 e voltar a Network. | O teclado zerava o status e o byte editado ocultava o pacote pendente. | Só em Network com switch ligado as duas entradas ficam sob controle da fila. Ao voltar, IN 1 vale `0x2A`, IN 2 vale `0x13` e ler IN 1 consome o pacote. |
| Aplicar 99 em IN 1, manter o campo focado, usar Ctrl+R e sair do campo. Arrastar um `.txt` e usar F5. | O campo gravava o valor antigo após Reset. Um arquivo alheio ao programa podia virar destino de gravação. | A entrada permanece zerada. A abertura aceita apenas `.asm`, `.as` e `.hex`. O arquivo de teste ficou intacto. |
| Alternar entre as seis abas a 1280×720 e ampliar para 160% a 960×600. | O editor ultrapassava a janela. Mudanças de escala podiam ocultar o controle focado. | Barras e textos se adaptam ao espaço. Em largura reduzida há rolagem vertical e o foco acompanha o editor. Controles de entrada receberam nomes acessíveis. |
| Executar `JMP 0` até o limite de 100 mil ciclos e exportar CSV. | A interface criava e descartava itens para o lote inteiro. | A árvore é reconstruída com o histórico retido. O CSV contém exatamente os ciclos 99.001 a 100.000. O aviso do limite ocupa uma linha apenas na tela. |

## Validação reproduzível

Na raiz do repositório, com SDK .NET 8 e Godot 4.7.2 .NET no Linux, execute os comandos abaixo. O diretório temporário isola as preferências que o teste da cena modifica.

```sh
dotnet build WwpuMiniSimulator.sln --nologo -v q
dotnet test WwpuMiniSimulator.sln --nologo -v q
dotnet test WwpuMiniSimulator.sln --no-build --nologo -v q --filter FullyQualifiedName~CpuA7Tests
XDG_DATA_HOME="$(mktemp -d)" timeout 45s godot --headless --path godot --script ../tests/godot/ExecutionTests.gd
```

- Compilação sem erros ou avisos. Passaram **214 de 214** testes xUnit. Os **15 casos do A7** geram 17 execuções parametrizadas e individuais. A suíte inclui [cinco novos casos do switch](../tests/Wwpu.Tests/VirtualNetworkSwitchTests.cs).
- O [teste da cena](../tests/godot/ExecutionTests.gd) passou sem janela e com X11/OpenGL em Mesa llvmpipe. Para repetir com janela, remova `--headless`.
- Em verificações suplementares com scripts temporários, os oito [exemplos](../examples/) chegaram a HLT pela interface. O exemplo inicial exibiu R3 = 128. O lote de 100 mil ciclos passou de 2,2–3,3 s para cerca de 0,55–0,69 s nesta máquina, incluindo a atualização do painel. O tempo varia com o ambiente.
- Um modelo de referência temporário comparou as 10 operações da ALU para todos os pares de bytes (655.360 casos). Comparou também cada uma das 65.536 palavras em Normal, GPU e Network com CFG inicial em `0x00`, `0x01`, `0x42`, `0x68`, `0x10` e `0x20` (1.179.648 passos verificados). Nenhuma divergência de execução apareceu nessa matriz. Esses números são separados da contagem xUnit.

## Limites e decisões preservadas

- `WwpuCpu.Step()`, ISA, ALU, assembler, GPU e opções B1–B10 permaneceram intactos. A pausa por Debug continua na interface. O switch permanece externo à CPU e `OUT 6` segue como endereço indireto padrão em Network.
- A matriz de palavras usa um estado inicial fixo de registradores, flags e memória por configuração. Não cobre todas as sequências de instruções nem todas as combinações de estado. O protocolo do switch continua provisório e os comandos de GPU indicados como stubs na SPEC §7 continuam assim.
- A verificação visual e de teclado foi feita no Linux. Leitores de tela, outros sistemas operacionais, hardware físico e exportações desktop não foram validados nesta revisão.
