# Revisão do PR #2 do Codex (`fbaa035`) contra a base atual

O Codex revisou a execução em cima da `main` antiga (`544ded0`: 204 testes, `SimulatorHost` ainda dentro do Godot, com o switch virtual da rede). Esta linha já tinha o núcleo separado da UI, o compilador de C e Python, o CFG de 8 bits e **sem** o switch (decisão A8, P5). Cada achado dele foi reproduzido aqui antes de portar: teste vermelho, correção, teste verde, um commit por assunto.

## O que foi portado (todos com regressão que falhava antes)

| Achado do Codex | Aqui | Commit | Teste |
|---|---|---|---|
| Com `Debug` ligado, "Executar N" ignorava o modo e "Até HLT/BP" ainda executava uma instrução (SPEC §4: só `Step` avança) | **Existia.** `RunBatch` checa o Debug antes de cada ciclo; "Executar N" também passa a parar | `0885dea` | `SimulatorHostTests.RunBatch_WithDebugAlreadyOn…`; `scripts/ui_execucao.gd` |
| `.hex` aberto: PC, breakpoint e coluna Linha da PM dependiam da montagem; `.hex` inválido desfazia o mapa | **Existia.** `GetSourceLine`/`GetProgramAddress` no host (montagem primeiro, depois `.hex`) | `82ad4b3` | `SimulatorHostTests.LoadedHex_…`, `FailedHexLoad_…`; cena |
| Endereço da PM não seguia a base binária | **Existia.** A solução dele (`FormatByte`) mostraria `-1` para 255 em "Com sinal": criado `NumberFormatter.FormatAddress`, usado também no PC do inspetor | `df9c229` | `NumberFormatterTests.FormatAddress_…`; cena |
| `STRX`/`LODX` ignorados marcavam `[Ra][Rb][Rd]` | **Existia.** Regra movida para `RegisterRoles` (Core) | `4c9d5f7` | `RegisterRolesTests` |
| Campo `IN n` com foco regravava o valor antigo depois do Reset | **Existia** | `96eade9` | cena |
| Arquivo alheio arrastado virava alvo de gravação | **Existia** (aqui o gatilho é Ctrl+S): só `.asm .as .c .h .py .hex` abrem | `afd9149` | `ProgramFileTests`; cena |
| Controles sem nome acessível, aba PM sem teclado | 54 controles sem nome; PM só por mouse | `ef5f962`, `e21761b` | cena (`_nomes_acessiveis`, `_pm_pelo_teclado`) |
| Matriz exaustiva (ALU 655.360 casos; 65.536 palavras × CFG) só em scripts temporários | Virou teste permanente, validado por mutação | `af923d5` | `ExhaustiveWordTests` |

## O que **não** foi portado (de propósito)

- `VirtualNetworkSwitch`, `NetworkActive`, `IsNetworkInput`, eco, teclado × fila RX, entradas travadas e os testes do switch: o switch virtual foi **removido** pelo autor (A8/P5, `6e0e282`). Não há entrega de pacotes para proteger.
- Reestruturação do layout com `ScrollContainer` na janela principal: esta linha usa `WindowFit` e `HFlowContainer`, e `scripts/check_ui_resolutions.sh` mede 52/52 combinações sem corte.
- Redesenho do log para lotes ≥ 1000 (`Rebuild`): `AppendTraces` já desenha só as últimas 1000 linhas.
- `docs/HANDOFF.md` e `README.md` dele (partiam da base antiga).

## Também conferido, sem achado

- Fuzz determinístico: 1.500 mutações por linguagem (assembly, C, Python) dos exemplos e 5.000 textos `.hex` nunca lançam exceção nem travam; numa caçada pontual de 60 mil por linguagem, também não.
- Diferencial do compilador com 400 sementes extras (≈ 20 mil programas e 24 mil expressões) sem divergência.
- `IN`/`OUT` com porta inválida e `BRC` 0/7 são recusados pelo **montador** de propósito (a CPU os tolera); o teste conta as 1.792 palavras afetadas.

## Como repetir

```sh
export PATH=$PATH:/root/.dotnet DOTNET_ROOT=/root/.dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build WwpuMiniSimulator.sln --nologo -v q
dotnet test  WwpuMiniSimulator.sln --nologo -v q
HOME=$(mktemp -d) $GODOT --headless --path godot -s /caminho/absoluto/scripts/ui_execucao.gd   # cena real; sai com 1 se algo falhar
```
