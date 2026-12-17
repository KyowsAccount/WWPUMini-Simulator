# HANDOFF — WWPU Mini Simulator

Documento vivo. Quem chega sem contexto deve conseguir continuar só com este arquivo, `CLAUDE.md`, `AGENTS.md`, `docs/SPEC.md` e `docs/DECISOES.md`. Última atualização: 14/12/2026 — PR #2 do Codex auditado e portado à base atual (`docs/REVISAO_EXECUCAO.md`), testes exaustivos e fuzz, `.exe` da `v1.0.0` pronto mas **ainda não publicado** (seção 9).

## 1. Em 12 linhas
- **O que é:** simulador da **WWPU Mini** (CPU de 8 bits, Harvard, sem pipeline, construída em redstone no Minecraft por **ZeroFlagged**), no estilo do simulador da BatPU-2 do mattbatwings. C# (`net8.0`) + Godot 4.7.2 .NET. Repositório `KyowsAccount/WWPUMini-Simulator`.
- **Branch de trabalho:** `claude/project-thread-cnpzvf` (tudo commitado e enviado; nenhum PR aberto — só abrir se o autor pedir). A `main` (com o PR #2 do Codex) já está no histórico por um merge `-s ours`: um PR desta branch para a `main` sai sem os conflitos da base antiga. **A `main` não tem `.github/`**: o workflow de release só existe nesta branch, então o botão "Run workflow" do GitHub só aparece depois do merge.
- **Estado verificado (14/12):** build 0 avisos; **807 testes**; layout 6/6; fumaça 43/43; contraste 14/14; **`ui_execucao.gd` 61/61** (inclui o SHA-256 inteiro pela janela); **52/52** combinações de resolução × escala sem nada cortado (seção 4).
- **Novo em 14/12:** correções do Codex que ainda valiam (Debug nos lotes, `.hex` com mapa de linhas, endereço da PM por base, `[Ra][Rb][Rd]`, campo IN com foco, arquivos alheios, nomes acessíveis, PM por teclado); `ExhaustiveWordTests` (ALU 655.360 casos + 65.536 palavras × 3 variantes × 12 CFG contra um modelo da SPEC) e `RobustnessTests` (fuzz); `scripts/ui_execucao.gd`.
- **Novo neste ciclo (13/12):** **compilador de C e Python** para o assembly da Mini (`src/Wwpu.Compiler`, `docs/COMPILADOR.md`), seletor de linguagem no editor, "Ver assembly gerado", aba "C e Python" na janela F1, exemplos `09`–`11`, F9 = breakpoint, log recolhido por padrão, acessibilidade (contraste, nomes, dicas), checagem automática de resoluções.
- **Antes de mexer:** rode a seção 4 e confira que está tudo verde. **Exporte o ambiente do .NET** (seção 3) ou o Godot dá `signal 11`.
- **Regra de ouro do autor:** o que ele definiu de propósito não se "corrige" (OF = 9º bit, PF = bit 7, etc.). Seção 7.
- **Não feito (de propósito):** V1 da CPU, entrega de pacotes na rede, registradores como fileiras de lâmpadas, montagem ao digitar, inteiros de 16 bits no compilador. Seção 11.

## 2. Pessoas e regras de trabalho
- **Usuário:** ZeroFlagged, criador da WWPU. Fala português; respostas em português. Prefere respostas curtas (até 10 linhas por tarefa), sem despejar arquivos no chat.
- **Regras (CLAUDE.md + pedido original):**
  - Um assunto por commit; um erro por vez, **teste de regressão escrito antes da correção** (ver que falha, depois consertar).
  - O que já funciona continua funcionando; rodar os testes ao fim de cada etapa.
  - Mudou o que está na especificação? **Pare e pergunte.** Ideias novas: sugerir e esperar o aval.
  - "Pronto" = você rodou e viu funcionando. O que não dá para testar precisa ser listado com o passo a passo do usuário (seção 9).
  - Edição mínima (ponytail): nada de abstração ou opção que ninguém pediu.
  - Atualizar este arquivo ao fim de cada etapa.
  - Leia só `docs/SPEC.md` (+ `docs/DECISOES.md`; `docs/COMPILADOR.md` se for mexer no compilador). Nunca o relatório técnico nem `PROMPT_MESTRE.md` inteiros: parte deles está **superada** pelas decisões do autor.
- **Subagentes** (`.claude/agents/`): `advisor` (Opus, só leitura; arquitetura e auditoria final — usado na troca de codificação, na separação núcleo/UI, na auditoria da etapa 4 e na do compilador) e `pesquisa` (Haiku; buscas e resumo de testes). O advisor não roda código: confira cada achado dele reproduzindo com um teste antes de corrigir.
- **Plugins autorizados:** Context7, Parallel, Firecrawl, Graphify (índice no commit `cda01c3`, desatualizado). Skills usadas: `ponytail`, `tdd-bugfix`, `blast-radius`, `superpowers:systematic-debugging`, `architect`, `unslop`, `design:accessibility-review`, `mattpocock-skills:code-review`, `superpowers:verification-before-completion`.

## 3. Ambiente (container Linux; nada disso vive no repositório)
Se o container for novo, reconstrua assim:

```bash
# .NET 8 (o repositório pede SDK 8.0.100 com rollForward latestFeature; o container usou 8.0.428)
curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
bash /tmp/dotnet-install.sh --channel 8.0 --install-dir /root/.dotnet

# Godot 4.7.2 .NET (mono) para Linux
mkdir -p /opt/godot && cd /opt/godot
curl -fsSL -o godot.zip https://github.com/godotengine/godot-builds/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_linux_x86_64.zip
unzip -q godot.zip   # o binário fica em Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64
```

- **Sempre, em CADA comando (cada chamada de shell começa do zero):** `export PATH=$PATH:/root/.dotnet DOTNET_ROOT=/root/.dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1`. Sem isso o Godot **dá `signal 11`** ao carregar a cena (no log com `--verbose`: "Failed to load hostfxr"). Já custou uma hora de investigação falsa nesta rodada. `scripts/check_ui_resolutions.sh` exporta sozinho.
- Nesta sessão o Godot estava em `/tmp/claude-0/s/318994540742/scratchpad/godot-dl/bin/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64` (pasta temporária, some). Abaixo, `$GODOT` é esse binário.
- **Exportar o `.exe` aqui:** `$HOME/.local/share/godot/export_templates/4.7.2.stable.mono/` precisa dos templates (`Godot_v4.7.2-stable_mono_export_templates.tpz`, ~1,2 GB, de godot-builds; `unzip` e mover `templates/*` para essa pasta). Rode a exportação com o **HOME real**: com `HOME=$(mktemp -d)` o Godot não acha os templates. `cp godot/export_presets.cfg.example godot/export_presets.cfg; dotnet build godot/Wwpu.Godot.csproj -c Release; $GODOT --headless --path godot --export-release "Windows Desktop" ../exports/windows/WWPUMiniSimulator.exe` (~10 s). Gera `.exe` + `.pck` (o runtime do .NET vai dentro do `.pck`; os dois ficam juntos). Não há Wine neste container: o `.exe` não foi executado.
- **Script com `-s` fora do headless:** use caminho **absoluto** (`-s /caminho/scripts/x.gd`); com `../scripts/x.gd` o Godot janelado já falhou. No `--headless` o caminho relativo `../scripts/x.gd` funciona.
- **Janela de verdade sem monitor:** `Xvfb :N -screen 0 1280x720x24 &`, depois `DISPLAY=:N $GODOT --path godot --rendering-driver opengl3 ...`. Captura: `DISPLAY=:N import -window root arquivo.png` (ImageMagick). Matar o Godot e o Xvfb depois. O `--headless` **não** serve para medir layout (a janela vira 64×64).
- **Configuração limpa do app:** rode com `HOME=$(mktemp -d)`. O app salva `user://settings.cfg` (inclusive se o log está recolhido); sem isso testes e capturas herdam o estado de execuções antigas.
- **Dirigir a interface por script:** um `SceneTree` em `scripts/*.gd` que instancia `res://Scenes/Main.tscn` e manda `InputEventKey` por `Input.parse_input_event`. Clique do mouse: `Viewport.push_input` com **coordenadas de janela** = `root.get_final_transform() * posição_no_canvas`. Os scripts do repositório mostram o padrão.
- **Higiene do Git:** o Godot cria `.uid`/`.import` não rastreados quando roda. O autor não aprovou commitá-los; confira `git status --short` depois de rodar o Godot e apague só o que foi gerado.

## 4. Verificação (rodar tudo antes de dizer "pronto")
```bash
dotnet build WwpuMiniSimulator.sln --nologo -v q            # 0 avisos, 0 erros (inclui o Godot e o compilador)
dotnet test  WwpuMiniSimulator.sln --nologo -v q            # 807 testes (os exaustivos levam ~8 s)
$GODOT --headless --path godot -s ../scripts/check_ui_min_size.gd   # 6 OK: mínimo da UI 1244x547 <= 1280x720 em cada aba
$GODOT --headless --path godot -s ../scripts/ui_smoke.gd            # 43 OK, 0 FALHA
$GODOT --headless --path godot -s ../scripts/check_ui_contrast.gd   # 14 OK: texto >= 4,5:1, bordas >= 3:1
HOME=$(mktemp -d) $GODOT --headless --path godot -s $PWD/scripts/ui_execucao.gd   # 36 OK (caminho ABSOLUTO): Debug nos lotes, .hex, PM, IN com foco, arquivo alheio, nomes
GODOT=$GODOT bash scripts/check_ui_resolutions.sh                   # 52 OK (13 resoluções × 4 escalas); ~25 min; precisa de Xvfb
```
- Os scripts `.gd` saem com código 1 se algo falhar. `ui_smoke.gd` cobre: erro do montador com coluna e sugestão, cursor indo ao erro, breakpoint por clique na margem e por **F9**, Ctrl+S, salvar/abrir, "Até HLT/BP" em laço infinito (< 1,5 s), janela F1, nomes acessíveis/dicas, **seletor de linguagem, F5 compilando C e Python, assembly gerado (e Esc fechando), erro de compilação com linha/coluna, breakpoint por linha do C, abrir `.py`**.
- `check_ui_contrast.gd` lê a paleta publicada pelo próprio tema (tipo `Palette`) e confere também a borda do `CodeEdit`, do `LineEdit` e do trilho do slider (≥ 3:1). Validado com mutação.
- `check_ui_fit.gd` (chamado pelo `.sh`): numa janela real, se o conteúdo cabe nenhum controle visível pode sair da área; se não cabe, a rolagem precisa estar visível nos eixos em que falta espaço. Validado com mutação (um controle fora da área → FALHA, exit 1). Resultado: 52/52 OK, de 800×600 a 3840×2160 (e 3440×1440) com escalas 100%, 150%, 200% e 70%.
- Resultado típico do layout: janela = 92% da área útil (mínimo 960×600), conteúdo mínimo 1244×547 lógico; a 150% de escala em telas pequenas a interface rola em vez de cortar.

## 5. Mapa do código
**`src/Wwpu.Core`** (C# puro, **sem Godot**; é onde mora toda regra da CPU):
- `Isa.cs`, `Alu.cs`, `WwpuCpu.cs`, `SimulatorOptions.cs`, `CfgMode.cs`, `CpuFlags.cs`, `CpuVariant.cs`, `StepTrace.cs`.
- `Assembler.cs` (diagnósticos com coluna e "Quis dizer…?"), `Disassembler.cs`, `HexLoader.cs`, `Gpu4Bagp.cs`.
- `SimulatorHost.cs`: sessão (programa, traces, OUT, breakpoints, `RunBatch` → `StopReason`); **`LoadAssembled(AssemblyResult, generatedAssembly)`** carrega um programa já montado e guarda o assembly gerado (`GeneratedAssembly`).
- `RegisterRoles.cs` (papéis Ra/Rb/Rd da última instrução, a partir do `StepTrace`), `NumberBase.cs` (`FormatAddress`: endereço sem sinal), `ClockScale.cs` (inclui `TakeDueSteps`), `LampFit.cs`, `WindowFit.cs`, `InstructionCatalog.cs`.

**`src/Wwpu.Compiler`** (C → assembly, Python → assembly; só depende de Wwpu.Core; detalhes em `docs/COMPILADOR.md`):
- `Lexer.cs` → `ParserBase.cs` (expressões) + `CParser.cs` / `PyParser.cs` → `Ast.cs` → `Resolver.cs` (nomes, escopos, constantes, recursão, tamanhos de vetor, dobra de 8 bits) → `CodeGen.cs` (registradores, comparações por carry, funções expandidas, vetores) → `SourceCompiler.cs` (texto + mapa linha-fonte) → **`ProgramBuilder.cs`** (palavras montadas com as linhas do código-fonte).
- `ConstMath.cs`, `Diagnostics.cs`, `LanguageGuide.cs` (texto e exemplos da aba "C e Python" da F1, testados).

**`godot/`** (só desenha e liga eventos; nenhuma regra):
- `Scripts/Main.cs` (`_Process`, `_Input`: F1, F5, F9, F10, Ctrl+S/R/±/0, Espaço) + `Main.Layout.cs`, `Main.Run.cs` (`BuildAndLoad`, troca de linguagem), `Main.Files.cs` (abrir/salvar por extensão).
- `AssemblyEditorPanel.cs` (editor, **seletor de linguagem**, "Ver assembly gerado"), `SourceHighlighters.cs` (realce de assembly, C e Python), `GeneratedAssemblyWindow.cs`, `ReferenceWindow.cs` (F1: 3 abas), `UiThemeFactory.cs`, `FieldColors.cs`, `InspectorSection.cs`, `PulseLamp.cs`.
- Painéis: `LampPanel`, `LampMatrixControl`, `LampTextureProvider`, `CpuRegsInspectorTab`, `RamInspectorTab`, `ProgramMemoryTab`, `PortsPeripheralsTab`, `FullStateTab`, `DatapathPanel`, `TraceBottomPanel`, `SimulatorSettings`.

**`tests/Wwpu.Tests`** (xUnit, 807): `SpecMatrixTests`, `Alu/Cpu*/Isa/Assembler/…`, `SimulatorHostTests`, `ProgramBuilderTests`, `ClockScaleTests`, `LampFitTests`, `InstructionCatalogTests`, `ComparisonTechniqueTests` e `CarryComparisonTests` (65.536 pares cada), e os do compilador: `CompilerBasicTests`, `CompilerFeatureTests`, `CompilerEdgeTests`, `CompilerErrorTests`, `CompilerRegressionTests` (achados da auditoria), `CompilerExamplesTests`, `LanguageGuideTests`, **`CfgImmediateTests`** (o CFG como imediato de 8 bits) e **`CfgEndToEndTests`** (assembly, C e Python), **`ExhaustiveWordTests`** (ALU e CPU inteira contra modelos da SPEC), **`RobustnessTests`** (fuzz), `RegisterRolesTests`, `ProgramFileTests`, **`ExtendedMemoryTests`**, **`LongProgramTests`** e **`CompilerExtendedMemoryTests`** (PAGE/BANK, RAM selecionável, programas de milhares de palavras), **`DemosTests`**, **`AdvancedExamplesTests`** (SHA-1/SHA-256/CRC-32 contra o .NET, Network, teclado, Tron), **`CompilerDifferentialTests` e `CompilerProgramDifferentialTests`** (expressões e programas aleatórios contra um interpretador em C#, em C e em Python, 30 sementes cada), com `CompilerHarness`.

**`scripts/`:** `check_ui_min_size.gd`, `ui_smoke.gd`, `ui_execucao.gd`, `capturar_demo.gd` (um PNG por lote de ciclos, na janela real, para montar GIFs), `check_ui_contrast.gd`, `check_ui_fit.gd`, `check_ui_resolutions.sh`, `export_desktop.sh`, `generate_lamp_textures.py`. **`examples/`:** `01`–`08` (assembly), `09_fibonacci.c`, `10_primos.py`, `11_ordenacao.c`, `kit/`, `demos/` e `avancados/`. **`.github/workflows/`:** só "Release Windows" (roda os testes e gera o `.exe`; **não** roda a cada push).

**`docs/`:** `SPEC.md` e `DECISOES.md` (normativas; seção final = decisões do autor A1–A12; decisões 26–39 = ciclo de melhoria e compilador), `COMPILADOR.md`, `AUDITORIA_INICIAL.md`, `PROMPT_MESTRE.md` e `WWPU_Mini_Technical_Report.md` (originais, **parcialmente superados**), `AUDITORIA_M2.md` e `AUDITORIA_FINAL.md` (anteriores a este ciclo; desatualizadas).

## 6. Fidelidade ao hardware: o que está implementado
Palavra de 16 bits, bit 0 = LSB: opcode `[4:0]`; A/porta/flag `[7:5]`; B `[10:8]`; escrita D `[13:11]`; imediato/alvo do PC/endereço da RAM `[15:8]` (RAM usa 7 bits, `[14:8]`). `CFG` = imediato de 8 bits em `[15:8]` (cada bit é um modo; o valor substitui todos). Bits não usados são ignorados (e gravados como 0 pelo montador).
Detalhe das 23 instruções, flags e modos: `docs/SPEC.md` §2–§4 e a janela F1 (`InstructionCatalog`).

## 7. Decisões do autor (normativas; não "corrigir")
1. Codificação da palavra como acima (A1, A10, A13). **O CFG é um imediato de 8 bits: `CFG 0x41` liga ZeroReg e SafeMode e desliga o resto; `CFG 0` desliga todos; ligar "mais um" exige repetir os já ligados.**
2. `BRC`: `1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF`; `0` e `7` nunca desviam.
3. `NF = PF E NÃO OF` (bit mais significativo e **não** carry).
4. O 9º bit (`OF`) é sempre 1 em `SUB`, `SUI`, `NAND`, `NOR`, `XNOR`. `ADD`/`ADI` guardam o carry real. `SafeMode` satura só `ADD`/`ADI`. Por isso **não existe "borrow"**: o compilador compara com o carry de `a + ~b` (`docs/COMPILADOR.md` §3).
5. `ZeroReg` desligado: `R0` captura todo resultado escrito no banco. Ligado: `R0` fixo em 0 (não lê, não escreve, não captura). O compilador não usa R0.
6. Assembly na ordem dos campos: `OUT porta, Rb`, `IN porta, Rd`, `BRC flag, alvo`, `JMP alvo`. Separador vírgula **ou espaço**; em `IN`/`OUT` o registrador pode ser `R7` ou só `7`. `BRC` aceita `1..6` ou `PF NF ZF NZF/!ZF NOF/!OF OF`.
7. Rede (documento oficial): `OUT 1` controle, `OUT 2` dado de rede, `OUT 3` IP, `OUT 6` índice de `STRX`/`LODX`; `IN 1` usuário, `IN 2` rede; mensagem de até 16 bytes terminada por `250`. O simulador **não** simula entrega de pacotes.
8. GPU: códigos provisórios `1..14` em `godot/gpu_commands.json` mantidos. `OUT 2..5` = `x1,x0,y1,y0`, `OUT 6` = comando, `IN 1` = retorno.
9. Confirmados como estão: Reset zera tudo menos a PM; `HLT` mantém o PC e só Reset retoma; `RomMode` vence `RCWCRAM`; PF/ZF olham o resultado bruto antes de saturar; opcodes 25–31 e `STRX`/`LODX` fora da Network agem como NOP com aviso (23 = `PAGE` e 24 = `BANK`, extensões A14/A15). `DEC` **não existe** no ISA.
10. RAM de **128 bytes por padrão** (endereço de 7 bits; indireto mascara com `& 0x7F`). **Extensão A15 (14/12/2026):** o seletor "RAM" oferece 256 B, 1 KB, 4 KB e 64 KB; o endereço efetivo é `((BANK<<8)|a8) & (RAM−1)` e `BANK imm` (opcode 24) escolhe o banco. **A14:** a memória de programa não tem mais o limite de 256 palavras (cresce em páginas de 256 até 65.536; PC de 16 bits) e `PAGE imm` (opcode 23) dá o byte alto dos alvos de `JMP`/`BRC`. O padrão original (128 B, 256 palavras) não muda.
11. **V1 (futuro, não implementar):** pipeline de 4 estágios, opcode de 6 bits, palavra de 19 bits, 16 registradores. Evitar decisões que prendam o simulador à Mini.

## 8. Histórico (mais recente primeiro dentro de cada grupo)
- **Revisão do PR #2 do Codex (14/12):** `0885dea` Debug nos lotes; `82ad4b3` `.hex` com mapa de linhas; `df9c229` `FormatAddress`; `4c9d5f7` `RegisterRoles`; `ef5f962` nomes acessíveis; `96eade9` campo IN com foco; `afd9149` só `.asm .as .c .h .py .hex` abrem; `e21761b` PM por teclado; `af923d5` testes exaustivos; `8da7a3c` fuzz; merge `-s ours` com a `main`. Tabela por achado, com o que **não** foi portado (o switch virtual, A8) em `docs/REVISAO_EXECUCAO.md`.
- **CFG imediato (13/12, correção do autor):** `CFG` é um imediato de 8 bits em `[15:8]` que **substitui** todos os modos de uma vez (decisão A13, substitui a A9); o assembly aceita número, `.define` e nomes com `|`; C e Python têm `cfg(valor)` com as constantes de modo e recusam valores com FlagsLock, RomMode, IgnoreJMPs ou RCWCRAM ligados (decisão 40). Exemplos 02 e 04, testes, F1, modo bancada (8 bits) e docs migrados.
- **Compilador, revisão e resoluções (13/12):** `879ba87`/`5df00d2` scripts de resolução; `2460aff` correções da auditoria; `7c1026c` testes de borda; `ed5043b` e `96ea186` docs; `b85decb` diferencial de programas; `ede8c59` exemplos 09–11 e otimizações (vetor sem teste do último elemento, flags sem `ADI` redundante); `f74881b` interface de C/Python; `cbb0b4e` `ProgramBuilder` e `LoadAssembled`; `7ae0837` comparação por carry nos 65.536 pares; `6d7b160` o compilador.
- **Rodada pós-auditoria:** `64b0d6d` docs; `0ab7eed` log recolhido por padrão (tela de lâmpadas 10 → 18 px em 1280×720); `f1e3604` clock sem rajada; `984ac27`, `258ca0b` HANDOFF e textos.
- **Acessibilidade e referência:** `152c442` nomes e dicas; `d180fa8` bordas ≥ 3:1; `79245df` F9; `9ac923f` janela F1; `6e21bb0` `InstructionCatalog`; `3134d2c` `check_ui_contrast.gd`.
- **Etapa 4b (visual):** `fd7888f` "sala de máquinas de redstone". **4a (núcleo/UI):** `ce52700`…`8b3bf72`.
- **Etapa 3 (uso):** `743e95e`, `5b069fb`, `9c5a8cd`, `e92d0c1`, `7bd719f`. **Etapa 2 (fidelidade):** `6efb4a6`, `6e0e282`, `072755c`, `f034c41`, `895f1c3`, `f70b5ac`, `7d6b1ad`, `958a25e`. **Etapa 1:** `0c54ce7`, `4d31769`.
- **Antes do ciclo:** M0–M8 originais (`61e364a` … `4fe841c`), `64d49aa`, `cda01c3`, `502cb44`, `abe3787` (workflow do `.exe`).

## 9. O que NÃO dá para testar aqui e como o usuário testa
Tudo abaixo precisa do **`.exe` do Windows**. **A release `v1.0.0` está pronta, mas NÃO foi publicada**: a sessão que a preparou (14/12/2026) não tem permissão de criar releases nem tags (a API respondeu "Creating, editing, or deleting releases is not permitted for this session type" e o proxy do git recusou o push da tag com 403). O pacote foi gerado de um clone limpo do commit `c6c4d4d` (o código é o mesmo dos commits seguintes, que só mexem em CI e docs), com exatamente os passos do workflow (zip de 72,9 MB, SHA-256 `d3c55915cfd117861ad9260dacf7a89a47ccce08ba964ff548e4e805062d6a99`; `.exe` + `.pck` + `gpu_commands.json` + `textures/`). Para publicar, na máquina do autor, uma das duas:
- **Pelo workflow (recomendado):** `git fetch origin && git tag v1.0.0 origin/claude/project-thread-cnpzvf && git push origin v1.0.0`. O workflow "Release Windows" roda a partir do commit da tag (não precisa estar na `main`), testa, exporta e publica o zip em Releases. Ele é idempotente: se a release já existir, só troca o arquivo.
- **À mão:** GitHub → Releases → Draft a new release → tag `v1.0.0` (Create new tag, alvo `claude/project-thread-cnpzvf`) → anexar o zip.

Depois, baixe o zip, extraia a pasta inteira e abra `WWPUMiniSimulator.exe`: o `.exe` e o `.pck` ficam juntos (o runtime do .NET vai dentro do `.pck`); `textures/` e `gpu_commands.json` ao lado são opcionais. **Ninguém executou esse `.exe` ainda**: aqui só foi possível exportar (sem Wine) e provar que o mesmo `.pck` embarcado inicializa o runtime e carrega os scripts C# num binário Linux exportado (`--headless --quit-after`, sem `DOTNET_ROOT`). A `main` não tem o workflow, então o botão "Run workflow" só existe depois do merge.
1. **Janela e DPI:** abrir em cada monitor/escala do Windows (100%, 125%, 150%). Deve ocupar ~92% da área útil sem corte e rolar se faltar espaço. A matriz de resoluções foi medida no Linux (Xvfb); o Windows pode reportar a área útil de outro jeito. `Ctrl +`/`Ctrl −`/`Ctrl 0` mudam a escala.
2. **Diálogos nativos:** Abrir/Salvar com os filtros novos (.asm, .c, .py, .hex), `Ctrl+S` sem arquivo, arrastar `.asm`/`.c`/`.py`/`.hex` para a janela.
3. **Teclado → IN 2:** marcar a opção, clicar fora do editor e usar `W A S D T Y J K`.
4. **Aparência:** fontes (a renderização no Windows pode diferir), foco visível com Tab, janelas F1 e "Assembly gerado" (`Esc` fecha), realce de C e Python.
5. **C e Python de ponta a ponta:** escolher C, F5, "Até HLT/BP", conferir `OUT 1`; abrir `examples/09_fibonacci.c`, `10_primos.py`, `11_ordenacao.c`; erro de compilação deve cair na linha certa.
6. **Revisão do Codex, na janela real:** com `CFG 4` (Debug) no programa, `Executar N`/`Até HLT/BP` não avançam e avisam; só `F10` avança. Abrir um `.hex`: o PC aparece na linha e F9 marca breakpoint. Aba PM em binário mostra `0b…`; `Enter` na coluna BP alterna o breakpoint. Arrastar um `.txt` ou `.png` é recusado.
7. **Tela cheia (F11):** alternar janela ↔ tela cheia no Windows (100%, 125%, 150%, dois monitores); ao voltar, a janela recupera tamanho e posição; fechar em tela cheia e reabrir deve abrir em tela cheia. Medido só no Linux (Xvfb sem gerenciador de janelas).
8. **Áudio:** não existe áudio. **Desempenho:** `loop: JMP loop` + "Até HLT/BP" deve voltar em menos de ~1 s.

## 10. Armadilhas já pisadas
- **Sem `DOTNET_ROOT` o Godot dá `signal 11`** (seção 3). Parece bug do app; não é.
- `Viewport.push_input` quer coordenadas de **janela**; `FileDialog` é modal (dar `hide()` nos testes); o nome do nó troca "." por "_" (use `SetTabTitle`); tema por `SetTypeVariation` + `SetStylebox`; `CheckBox` precisa de ícones próprios; `CodeEdit` tem margem de breakpoints própria, mas quem manda é o `SimulatorHost`.
- `BBCode`: `[` abre etiqueta (`v[i]` vira itálico) — escrever `[lb]` (ver `ReferenceWindow.Escape`).
- `AppendTraces` só cria linhas de UI para as últimas 1000, senão um laço infinito congela a tela.
- O histórico de `OUT` do host é **do mais recente para o mais antigo**.
- Compilador: `GenExpr` devolve constante, registrador de variável ou o temporário mais baixo livre; com `dest` o valor termina nesse registrador. Operações de vários passos calculam num temporário e movem no fim (senão `x = f(x)` corrompe). `EmitFlagsOf` pula `ADI r, 0` se a instrução anterior já deixou as flags do registrador (desligado com SafeMode). A lowering do `for … in range` do Python tem guarda contra estouro para |passo| ≥ 2 e avalia início e fim antes de dar o primeiro valor à variável.
- Edição por Python com `str.replace` exige trecho único; confira com `assert s.count(old) == 1`.

## 11. Decisões em aberto e sugestões (esperam o aval do autor)
**Confirmar com o autor**
- **"Executar N" também respeita o Debug** (antes ignorava o modo). Segui a SPEC §4 ("CPU avança apenas por `Step`") e o Codex; se o autor quiser que "Executar N" seja um comando explícito que atravessa o Debug, é só passar `stopOnDebugMode: false` em `OnRunNCyclesPressed` e ajustar a decisão 41.
- `255` em `OUT 1` limpa `IN 1` e `IN 2`: **hipótese** minha, marcada assim em `SPEC.md` §7b.
- Arquivos `.hex` antigos (layout anterior da palavra) **não valem**.
- Comandos de GPU `1..14` provisórios; só `CHR`, `NMB` e `NMD` têm o formato do operando provisório (stub). `MBC`, `CCH`, `CCB` e `CNB` estão completos desde a A16 (14/12/2026). Falta o autor dizer quais nibbles são o caractere (e a posição) e o número, e os códigos binários.
- Breakpoints são por **endereço da PM**: sobrevivem a remontar/carregar `.hex`; remontar com o código alterado pode levá-los a outra linha. Decidir se remontar limpa ou desloca.

**Limites conhecidos (não corrigidos de propósito, baixa prioridade)**
- Depois de uma montagem que **falha** (F5), o mapa linha↔endereço some (o texto do editor já não corresponde ao programa que continua carregado): o PC deixa de ser realçado e a margem não mostra os breakpoints, que seguem ativos no host. Vale para programa montado e para `.hex` (cujo texto desmontado pode ter `IN`/`OUT`/`BRC` com seletor inválido, que o montador recusa de propósito).
- Breakpoint por clique marca só o **primeiro endereço** da linha: numa função expandida em dois lugares só a primeira cópia para; num `for`, só a inicialização.
- Salvar C com extensão `.py` (ou o contrário) não troca a linguagem; ao reabrir vale a extensão.
- `range(5, -1, -1)` em Python não roda (o fim `-1` vira 255; sem inteiros com sinal). Está documentado em `LanguageGuide`/`COMPILADOR.md`.
- Na Network, índice de vetor fora do limite acessa outra posição da RAM (máscara `0x7F`).
- `GenInline` copia o corpo da função a cada chamada: programas com muitas chamadas ficam grandes (sem limite desde A14, mas cada `PAGE` custa ciclos). Sub-rotinas compartilhadas (retorno por despacho) resolveriam.
- A barra de topo ocupa 3 linhas em 1280×720 (o rótulo "Efetivo" sozinho na terceira); dá para fundir no estado e ganhar ~25 px.
- Quem já tem `user://settings.cfg` com `trace_expanded=true` continua com o log aberto até clicar em **Recolher**.
- Em telas de 800×600 sem zoom a interface cabe, mas o texto fica pequeno (~9 px); o zoom (`Ctrl +`) resolve, passando a rolar.
- O pulso da lâmpada e a tela de lâmpadas piscam conforme o programa do usuário (inerente a um simulador de lâmpadas); não há opção "reduzir movimento".

**Sugestões**
1. **CI a cada push:** `dotnet test` e os scripts Godot no GitHub Actions (hoje só o workflow de release roda os testes).
2. **Painel "Problemas" ao vivo:** compilar/montar enquanto digita (com atraso).
3. **"Executar até o cursor"** (Ctrl+F10) e breakpoint condicional.
4. ~~Registradores como fileiras de 8 lâmpadas~~ (feito em 17/12/2026, ver seção 21).
5. **Botão "inserir exemplo"** na janela F1; mais exemplos em C e Python.
6. **`.gitignore` para `.uid`/`.import`** do Godot (ou commitá-los; Godot 4.4+ recomenda os `.uid`).
7. **Compilador:** inteiros de 16 bits, vetores como argumento, `switch`, sub-rotinas compartilhadas, propagação de constantes mais forte, e um alvo para a V1 quando ela existir.

## 12. Como retomar
1. `git status --short` e `git log --oneline | head` (esperado: árvore limpa em `claude/project-thread-cnpzvf`).
2. Rodar a seção 4 (com o ambiente da seção 3) e comparar com os números acima.
3. Ler o pedido novo do autor; se mexer na especificação, parar e perguntar.
4. Teste vermelho antes da correção; um commit por assunto; atualizar este arquivo e os docs normativos que mudarem; `git push -u origin claude/project-thread-cnpzvf`.
5. Não abrir PR sem pedido. Responder em até 10 linhas, em português, dizendo o que foi rodado e o que ficou sem teste.

## 13. Kit de testes do Codex (`examples/kit/`, PR #3, 14/12/2026)
Sete programas em Assembly (`01`–`07`), mais `testes.c` e `testes.py`, com oito cenários de saída conferida (`examples/kit/README.md`) e o teste `ExamplesTests.Kit_ConfereSaidas`. Foram escritos na **sintaxe antiga** (`CFG Debug, 1`, `OUT R1, 1`) e na base com switch; ao mesclar na linha atual foram **portados** para o CFG de 8 bits (A13) e para a ordem de operandos do autor (`OUT porta, Rb`, A7), mantendo as saídas esperadas. O `ExamplesTests` do kit é o teste de regressão (falhava antes do porte).

## 14. Demos visuais (`examples/demos/`, 14/12/2026)
Sete programas para a variante GPU (3 assembly, 2 C, 2 Python), descritos em `examples/demos/README.md`: Sierpinski, bolinha quicando, espiral, crivo de Eratóstenes (C, `OUT 1` = 54), Pong que joga sozinho (C, 220 de 256 instruções; placar em `OUT 1` porque `OUT 2..6` são da GPU), Regra 30 e hélice (Python). `DemosTests` (10 testes) confere cada uma contra um modelo independente, quadro a quadro nas que não terminam. Todas rodaram também na janela real (`scripts/capturar_demo.gd` + Xvfb). Armadilhas: `OUT 2..6` são da GPU (não use como saída de dados); `SUB/SUI` deixam OF sempre ligado, então laços terminam por `ZF` (contadores 16..1 aproveitam a máscara de 4 bits das coordenadas); sortear com `f & 3` ressoa com o período da bola, por isso o Pong erra por contador (a 4ª defesa).

## 15. Programa sem limite, RAM selecionável e programas avançados (14/12/2026)
Por decisão do autor (A14, A15 em `docs/DECISOES.md`; SPEC §1 e tabela de opcodes): a PM cresce em páginas de 256 com `PAGE imm` e a RAM é escolhida por um seletor na barra de cima (`SimulatorSettings.RamSize`, salvo em `[cpu] ram_size`; trocar remonta o programa) com `BANK imm`.
- **Núcleo:** `WwpuCpu` (`ProgramMemorySize`, `RamSize`, `Page`, `Bank`, PC `int`), `Assembler.Assemble(source, variant, ramSize)` insere `PAGE` antes de cada `JMP`/`BRC` **só** quando o programa passa de 256 palavras (um `PAGE n` manual logo antes de um salto dispensa o automático, para a desmontagem de um `.hex` grande remontar igual), `NumberBase.FormatAddress/TryParseAddress` (4 dígitos hex acima de 255).
- **Compilador:** `Compile/Build(..., ramSize)`; invariante: o código gerado sempre volta ao **banco 0** (`BANK b` antes e `BANK 0` depois de acessar um endereço ≥ 256); vetor de até 255 elementos, sempre inteiro dentro de um banco; mensagem de RAM esgotada manda escolher mais RAM.
- **UI:** abas PM (página) e RAM (banco, 32 linhas = 256 B) com SpinBox; "Estado completo" mostra PAGE/BANK. Mínimo da UI continua ≤ 1280×720.
- **`Até HLT/BP`:** o limite de segurança subiu de 100.000 para **2.000.000** de ciclos (clicar de novo continua); `RunBatch` agora devolve só as últimas `MaxTraceLines` linhas (antes guardava todas: o SHA-256 levava 8,7 s e 1,2 GB, agora 2,2 s). Loop infinito + `Até HLT/BP` trava a janela ~1 s.
- **`examples/avancados/`** (`README.md`): `crc32.c`, `sha1.c` (RAM padrão, Network, 3 páginas de PM), **`sha256.c`** (Network, **precisa de 1 KB**: a tabela K são 4 vetores de 64 bytes, um por byte da constante, porque vetor tem no máximo 255 elementos; 5.102 palavras, 4.961.313 ciclos), `teste_network.c`, `teste_teclado.asm`, `tron.py`; todos em `AdvancedExamplesTests`. Tutorial de C e Python: `docs/TUTORIAL_C_PYTHON.md` (não há aba dele na F1).
- **Armadilhas:** o runner de bancada fora do repo precisa ser recompilado após mexer no Core; `ui_execucao.gd` leva ~1 min por causa do SHA-256; ao testar variantes de RAM no Godot, voltar o seletor para 128 B no fim (fica salvo em settings).
- **Release:** a sessão não cria tags/releases (403). Para publicar: `git tag v1.0.0 && git push origin v1.0.0` no computador do autor, ou Actions → "Release Windows" → Run workflow (o workflow já inclui `examples/`).

## 16. GPU: operandos e buffers (A16, 14/12/2026)
O autor descreveu as 14 instruções da GPU (fotos das placas): três operandos generalizados (**Clear**, **Move Buffer**, **Display**) cujo alvo a própria instrução define; só o display de número não tem buffer; sem prefixo C/M escreve no buffer; `DRW` é Bresenham e `MBS` puxa o buffer para a tela. `GpuCommandCatalog` (`src/Wwpu.Core`) guarda o papel de cada uma (usado no painel Portas e na F1, regra "GPU"); `GpuCommandModelTests` confere o modelo; `Gpu4Bagp` não marca mais `MBC/CCH/CCB/CNB` como stub. **Armadilha:** o `C` de `CHR` é de *Character*, não de Clear. **Aberto (perguntar ao autor):** os códigos binários e o formato de `CHR` (caractere e posição), `NMB` e `NMD`; hoje (A17) `CHR` guarda o ASCII `(x1<<4)|x0` no buffer de 16 posições e `NMB` mostra `(x1<<4)|x0`.

## 17. GPU no compilador (A17, 14/12/2026)
Pedido do autor: `print("Hello, World!")` e outros comandos novos em C e Python. Funções embutidas **só na variante GPU** (`Resolver.GpuBuiltins`; função do programa com o mesmo nome tem prioridade, então nenhum programa antigo quebra): `print`/`puts`/`printf` (texto, `StrLit` no AST, só como 1º argumento), `print(x)`/`printf("%d", x)`/`number(x)`, `pixel`, `line`, `show`, `clear`, `read_pixel`. `CodeGen.GenGpuCall`: texto = `CCB` + um `CHR` por caractere (OUT 2 = nibble alto, OUT 3 = baixo) + `MBC`; número = `NMB` com `x >> 4` e `x & 15` (a expressão é avaliada duas vezes, por isso não aceita chamadas). Os códigos de comando vêm da tabela de comandos da GPU em uso (`SourceCompiler.Compile(..., gpuCommands)`, a UI passa `Cpu.Gpu.CommandTable`), então editar `gpu_commands.json` vale também para o compilador (A revisão de 15/12 achou o contrário; corrigido na §20). `CHR` passou a ser ASCII em `(x1<<4)|x0` (provisório). `clear_buffer()` (CSB) existe para animar sem piscar (o `clear()` limpa a tela também). Demos `08_ola_mundo.py` e `09_escada.c`; em `examples/avancados/`: `jogo_da_velha.c` (dois jogadores, teclado em IN 2, tabuleiro só com `pixel`, casas vazias = ponto, casa escolhida vazia = `+`, placar no display de número: dezena X, unidade O) e `contador_0_255.c` (`number(i)` de 0 a 255; cada número custa ~60 ciclos); testes em `CompilerGpuTests` e `DemosTests`; guia F1 "A GPU em C e Python". **Armadilhas:** `print` em Normal/Network é erro (diz para usar `out`); o texto aceita só ASCII 32..126 e até 16 caracteres; `print` troca a linha inteira (não acrescenta).

## 18. Cobrinha (`examples/avancados/cobrinha.c`, 15/12/2026)
Jogo da cobrinha só com `print`, `pixel`, `clear_buffer` e o teclado em IN 2 (W A S D, T/Y recomeça). **Limite de projeto: o clock vai no máximo a 2000 Hz** (`ClockScale.MaxHz`), então cada quadro tem de custar poucas instruções (hoje ~258 ciclos, uns 7 quadros por segundo a 2000 Hz). Por isso: a GPU só acende lâmpadas (não apaga uma), o desenho é apagado e refeito a cada quadro; o corpo fica em dois vetores de 16 posições acessados **só com índice constante** (índice variável custa 4 instruções por elemento na variante GPU e estouraria o quadro), com o código "desenrolado" (16 pixels e 15 cópias escritas à mão); colisão com o corpo usa `read_pixel` no desenho do quadro anterior (o rabo conta como corpo: não dá para perseguir o próprio rabo); a comida pisca (quadros pares) e é sorteada por um gerador `seed = seed*5 + 1`, conferida contra os 16 pedaços; o teclado é lido 4 vezes por quadro (`tecla |= inp(2)`) para um toque rápido não se perder. Cobra de 3 a 16 pedaços (vence com 16, "Voce venceu!"). **Testes (`AdvancedExamplesTests`, 7):** um **modelo da cobrinha escrito de novo em C#** joga lado a lado com a CPU, quadro a quadro (tela, texto e número idênticos): começo, curva, tecla oposta ignorada, comer, parede e recomeço, 900 quadros com teclas aleatórias (várias mortes e recomeços) e um jogador esperto (BFS) que come 13 comidas e vence. A tecla fica apertada só nos primeiros 120 passos do quadro (como um toque). **Armadilha:** como o `quadro` e a `seed` mudam a cada quadro vivo e o recomeço não os zera, o modelo precisa repetir exatamente essa ordem.

## 19. Pedido de revisão ao Codex (preparado em 15/12/2026)
O autor pediu `/codex:review` da branch inteira. **Esta sessão não tem nenhuma ferramenta do Codex**, então a revisão **não foi feita aqui**: quem for rodar (o autor, ou o Codex numa sessão dele) deve começar por este roteiro.
- **Já revisado pelo Claude (`/code-review` nível high, 15/12):** 7 achados, corrigidos na seção 20; o Codex ainda não olhou. Esta revisão deve partir do estado depois da seção 20.
- **Escopo:** branch `claude/project-thread-cnpzvf`, os 11 commits desde o merge do PR #4 na `main` (`0a7c0a1`; ~80 arquivos, +4,3 mil linhas): `git log --oneline 0a7c0a1..HEAD` e `git diff 0a7c0a1..HEAD`. Para "o código inteiro": `src/Wwpu.Core`, `src/Wwpu.Compiler`, `godot/Scripts`, `tests/Wwpu.Tests`, `docs/`, `examples/`, `scripts/`.
- **Como rodar tudo (seção 3 e 4 deste arquivo):** `dotnet build WwpuMiniSimulator.sln --nologo -v q` (0 avisos), `dotnet test WwpuMiniSimulator.sln --nologo -v q` (807 passam, ~16 s), os scripts do Godot (`ui_smoke.gd` 43, `ui_execucao.gd` 58, `check_ui_min_size.gd` 6, `check_ui_contrast.gd` 14) e `scripts/check_ui_resolutions.sh` (52 combinações, ~25 min).
- **O que conferir, em ordem de risco:**
  1. **PAGE/BANK e RAM selecionável (A14, A15):** `WwpuCpu` (PC de 16 bits, `_page`, `_bank`, `DirectRamAddress`, `TryResolveIndirect`, `Branch`), `Isa`/`Disassembler`, `Assembler` (passo 1b: `PAGE` antes de cada `JMP`/`BRC` só acima de 256 palavras; remapeamento de rótulos; `PAGE` manual), `HexLoader`, `NumberBase.FormatAddress/TryParseAddress`. Procure: salto para a página errada, rótulo fora de lugar, `PAGE n` manual que some, endereço de RAM que vaza do banco, `Reset`/`Snapshot` esquecendo `_page`/`_bank`, e comportamento com os padrões (128 B, 256 palavras) **idêntico ao hardware original**.
  2. **Compilador:** bancos de RAM (`BANK b` antes e `BANK 0` depois; vetor inteiro dentro de um banco; mensagem de RAM esgotada), e as **funções da GPU** (A17: `print`/`puts`/`printf`/`number`/`pixel`/`line`/`show`/`clear`/`clear_buffer`/`read_pixel`; `StrLit`; `GenGpuCall`, `GenPrint`, `GenNumber`). Procure: função do usuário com o mesmo nome perdendo para a embutida, expressão avaliada duas vezes em `print(x)`, registrador temporário vazando (`_top`), erro de variante.
  3. **GPU:** `GpuCommandCatalog` (A16) e `Gpu4Bagp` (`CHR` com ASCII em `(x1<<4)|x0` é **provisório**; `MBC/CCH/CCB/CNB` completos).
  4. **Interface:** seletor de RAM (`Main.Layout/Run/Files`), abas PM e RAM (`ProgramMemoryTab`, `RamInspectorTab`), painel Portas, `RunBatch` (devolve só as últimas `MaxTraceLines`) e o limite de 2 milhões de ciclos do "Até HLT/BP".
  5. **Testes e exemplos:** se os testes novos realmente falhariam sem a correção; `examples/avancados` (SHA-1, SHA-256, CRC-32, Network, teclado, Tron, jogo da velha, contador, cobrinha) e `examples/demos`.
  6. **Docs:** SPEC §1/§7, DECISOES (A14 a A17), COMPILADOR, TUTORIAL_C_PYTHON e este arquivo devem dizer o mesmo que o código.
- **Pontos conhecidos para o revisor não perder tempo (ou para decidir):** `CHR`/`NMB`/`NMD` com formato provisório e códigos 1..14 da GPU provisórios (o autor ainda não definiu); "Executar N" respeitando Debug (seção 11); a sessão não cria tags nem releases; `Até HLT/BP` com laço infinito trava a janela ~1 s; `print` troca a linha inteira (não acrescenta); só ASCII 32..126 e 16 caracteres; na cobrinha o rabo conta como corpo.
- **Regras do autor que a revisão não deve "corrigir"** (seção 7): OF = 9º bit, `NF = PF E NÃO OF`, `SUB/SUI/NAND/NOR/XNOR` com OF sempre 1, ZeroReg, BRC 1..6, CFG como imediato de 8 bits, RAM padrão de 128 bytes, e as extensões A14 a A16 (decisões dele de 14/12/2026).
- **Como entregar o resultado:** achados em lista (arquivo:linha, o que está errado, como reproduzir); um commit por assunto, teste vermelho antes da correção, tudo em `claude/project-thread-cnpzvf`; mudança de especificação só com o aval do autor.

## 20. Correções da revisão de 15/12/2026 (`/code-review` nível high, `0a7c0a1..HEAD`)
Sete achados; seis corrigidos, cada um com teste vermelho antes (o sétimo, o `CHR`, depende do autor, ver abaixo).
1. **Argumentos da GPU se atropelavam** (`pixel(2, f(5))` com `f` desenhando, `pixel(x, read_pixel(a, b))`): `CodeGen.GpuPorts` calcula **todos** os argumentos antes do primeiro `OUT` (`CompilerGpuTests`).
2. **Alvo numérico de `JMP`/`BRC` em programa com `PAGE` automático:** continua sendo o **número da instrução** (vira o endereço novo; além do fim é erro que manda usar rótulo); com `PAGE` manual o alvo é o byte baixo, como antes (`LongProgramTests`).
3. **Compilador e `gpu_commands.json`:** `GpuCommandTable.TryGetCode`; `SourceCompiler.Compile` e `ProgramBuilder.Build` recebem a tabela (padrão = `GpuCommandTable.Default`); comando ausente da tabela é erro de compilação.
4. **Desmontador:** `Disassemble(..., ramSize)` mascara o endereço de `STR`/`LOD` (com 128 bytes o bit 15 do campo não existe); `SimulatorHost.LoadHex` passa o tamanho da RAM, então um `.hex` com esse bit volta a remontar.
5. **RAM menor que o programa:** `SimulatorHost.UnloadProgram()`; a UI o chama quando a remontagem falha depois de trocar o tamanho (o programa antigo não roda mais na RAM nova). Coberto em `ui_execucao.gd` (confirmei que a checagem falha sem a correção).
6. **Função do programa com nome de `print`/`puts`/`printf` chamada com texto:** erro que explica (antes "Expressão não suportada").
7. **`CHR` em ASCII `(x1<<4)|x0` sem o aval do autor (regra do CLAUDE.md):** **não revertido**, porque o `print("Hello, World!")` pedido por ele depende de um formato; a decisão é do autor e foi perguntada de novo (A17 em `docs/DECISOES.md`). Se ele escolher outro formato, só mudam `Gpu4Bagp` (casos `Chr`/`Nmb`/`Nmd`), `CodeGen.GenPrint`/`GenNumber` e os testes `GpuCommandModelTests` e `CompilerGpuTests`.

## 21. Aba CPU em lâmpadas e interface estável (17/12/2026, branch `claude/lampadas-e-estabilidade`)
- A aba CPU desenha a próxima instrução, o último passo, os registradores e as flags em `godot/Scripts/CpuLampsView.cs`, um controle de altura fixa. A frase do último passo vem de `Wwpu.Core/StepExplainer.cs` (só lê o `StepTrace`; testes em `StepExplainerTests`).
- Acima de 10 Hz a aba CPU redesenha a cada 100 ms e não marca leitura/escrita; pausado ou em clock baixo, marca tudo.
- **Armadilha:** um `Label` cujo texto muda com o programa rodando muda a largura/altura mínima e faz a interface tremer (o da aba RAM inflava a janela inteira). Use `ClipText`, largura reservada ou desenhe o texto. `scripts/check_ui_estabilidade.gd` pega isso.
- No Windows, 5 verificações do `ui_execucao.gd` já falhavam antes desta branch (arquivo temporário aberto para escrita ao soltar o `.hex`).
