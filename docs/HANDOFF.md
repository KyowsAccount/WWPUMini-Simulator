# HANDOFF — WWPU Mini Simulator

Documento vivo. Quem chega sem contexto deve conseguir continuar só com este arquivo, `CLAUDE.md`, `AGENTS.md`, `docs/SPEC.md` e `docs/DECISOES.md`. Última atualização: 13/12/2026, ciclo de melhoria concluído (etapas 1 a 4) mais a rodada de correções pós-auditoria (seção 11).

## 1. Em 10 linhas
- **O que é:** simulador da **WWPU Mini** (CPU de 8 bits, Harvard, sem pipeline, construída em redstone no Minecraft por **ZeroFlagged**), no estilo do simulador da BatPU-2 do mattbatwings. C# (`net8.0`) + Godot 4.7.2 .NET. Repositório `KyowsAccount/WWPUMini-Simulator`.
- **Branch de trabalho:** `claude/project-thread-cnpzvf` (tudo commitado e enviado; nenhum PR aberto — só abrir se o autor pedir).
- **Estado:** build com 0 avisos; **388 testes** passando; verificações de interface: layout 6/6, fumaça 25/25, contraste 14/14. Telas conferidas por captura em 1024×768, 1280×720, 1366×768 e 1920×1080.
- **Feito neste ciclo:** auditoria contra a especificação do autor → correções de fidelidade (cada uma com teste que falhava antes) → usabilidade → separação núcleo/UI → visual próprio → janela de instruções (F1) → projeto do compilador (`docs/COMPILADOR.md`, só desenho).
- **Não feito (de propósito):** compilador (só projeto), V1 da CPU, entrega de pacotes na rede, registradores como fileiras de lâmpadas, montagem ao digitar. Ver seção 11.
- **Antes de mexer:** rode os comandos da seção 4 e confira que está tudo verde.
- **Regra de ouro do autor:** o que ele definiu de propósito não se "corrige" (OF = 9º bit, PF = bit 7, etc.). Seção 7.

## 2. Pessoas e regras de trabalho
- **Usuário:** ZeroFlagged, criador da WWPU. Fala português; respostas em português. Prefere respostas curtas (até 10 linhas por tarefa), sem despejar arquivos no chat.
- **Regras (CLAUDE.md + pedido original):**
  - Um assunto por commit; um erro por vez, **teste de regressão escrito antes da correção** (ver que falha, depois consertar).
  - O que já funciona continua funcionando; rodar os testes ao fim de cada etapa.
  - Mudou o que está na especificação? **Pare e pergunte.** Ideias novas: sugerir e esperar o aval.
  - "Pronto" = você rodou e viu funcionando. O que não dá para testar precisa ser listado com o passo a passo do usuário (seção 9).
  - Edição mínima (ponytail): nada de abstração ou opção que ninguém pediu.
  - Atualizar este arquivo ao fim de cada etapa.
  - Leia só `docs/SPEC.md` (+ `docs/DECISOES.md`). Nunca o relatório técnico nem `PROMPT_MESTRE.md` inteiros: parte deles está **superada** pelas decisões do autor.
- **Subagentes** (`.claude/agents/`): `advisor` (Opus, só leitura; só para arquitetura ou auditoria final — foi consultado na troca de codificação e na separação núcleo/UI) e `pesquisa` (Haiku; buscas e resumo de testes).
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

- **Sempre exporte antes de qualquer comando:** `export PATH=$PATH:/root/.dotnet DOTNET_ROOT=/root/.dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1`. Scripts rodados com `nohup` perdem o PATH: exporte dentro deles (isso já gerou capturas em branco).
- Nesta sessão o Godot estava em `/tmp/claude-0/s/318994540742/scratchpad/godot-dl/bin/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64` (pasta temporária, some). Abaixo, `$GODOT` é esse binário.
- **Capturas de tela** (sem monitor): `Xvfb :N -screen 0 1280x720x24 &`, depois `DISPLAY=:N $GODOT --path godot --rendering-driver opengl3 &`, esperar ~20 s e `DISPLAY=:N import -window root arquivo.png` (ImageMagick). Repetir com 1024x768, 1366x768 e 1920x1080. Matar o Godot e o Xvfb depois (não deixar processo para trás).
- **Dirigir a interface por script:** um `SceneTree` em `scripts/*.gd` que instancia `res://Scenes/Main.tscn` e manda `InputEventKey` por `Input.parse_input_event`. Clique do mouse: `Viewport.push_input` com **coordenadas de janela** = `root.get_final_transform() * posição_no_canvas` (o stretch `canvas_items` muda a escala). Os scripts do repositório (`ui_smoke.gd`, `check_ui_*.gd`) mostram o padrão.
- **Higiene do Git:** o Godot cria arquivos `.uid`/`.import` não rastreados quando roda. O autor não aprovou commitá-los; confira `git status --short` depois de rodar o Godot e apague só o que foi gerado.

## 4. Verificação (rodar tudo antes de dizer "pronto")
```bash
dotnet build WwpuMiniSimulator.sln --nologo -v q            # 0 avisos, 0 erros
dotnet test  WwpuMiniSimulator.sln --nologo -v q            # 388 testes
dotnet build godot/Wwpu.Godot.csproj --nologo -v q          # necessário antes dos scripts Godot
$GODOT --headless --path godot -s ../scripts/check_ui_min_size.gd   # 6 OK: mínimo da UI 1244x666 <= 1280x720 em cada aba
$GODOT --headless --path godot -s ../scripts/ui_smoke.gd            # 25 OK, 0 FALHA
$GODOT --headless --path godot -s ../scripts/check_ui_contrast.gd   # 14 OK: texto >= 4,5:1, bordas >= 3:1
```
- Cada script sai com código 1 se algo falhar. `ui_smoke.gd` cobre: erro do montador com coluna e sugestão, cursor indo ao erro, breakpoint por clique na margem e por **F9**, rótulo não vira breakpoint, Ctrl+S sem arquivo, salvar/abrir, abrir arquivo inexistente, matriz de lâmpadas cabendo, "Até HLT/BP" em laço infinito (< 1,5 s), janela F1 (23 instruções, busca, Esc) e nomes acessíveis/dicas dos controles.
- `check_ui_contrast.gd` lê a paleta publicada pelo próprio tema (tipo `Palette` em `UiThemeFactory.CreateTheme()`). Foi validado com uma mutação (cor de texto ruim → exit 1).
- Resultado medido do `check_ui_min_size`: 1244×666 em todas as abas (a janela é medida em lógico 1280×720; abaixo disso a tela rola).

## 5. Mapa do código
**`src/Wwpu.Core`** (C# puro, **sem Godot**; é onde mora toda regra):
- `Isa.cs`: opcodes, codificação/decodificação, `BrcCondition`, `FieldSpans` (faixas de bits coloridas pela UI).
- `Alu.cs`: ALU e flags (`q` de 9 bits). `WwpuCpu.cs`: CPU, `Step()` → `StepTrace`. `SimulatorOptions.cs`: hipóteses em aberto isoladas. `CfgMode.cs`, `CpuFlags.cs`, `CpuVariant.cs`, `StepTrace.cs`.
- `Assembler.cs` (diagnósticos com coluna e "Quis dizer…?"), `Disassembler.cs`, `HexLoader.cs`.
- `Gpu4Bagp.cs` (+ `GpuCommandTable`), `SimulatorHost.cs` (sessão: programa, traces, histórico de OUT, breakpoints, `RunBatch` → `StopReason`).
- `NumberBase.cs` (`NumberFormatter`), `ClockScale.cs`, `LampFit.cs`, `WindowFit.cs`, `InstructionCatalog.cs` (dados da janela F1).

**`godot/`** (só desenha e liga eventos; nenhuma regra aqui):
- `Scripts/Main.cs` (ciclo de vida, `_Process`, `_Input`: F1, F5, F9, F10, Ctrl+S/R/±/0, Espaço) + `Main.Layout.cs` (monta a UI), `Main.Run.cs` (execução), `Main.Files.cs` (abrir/salvar/drag-and-drop).
- `UiThemeFactory.cs` (paleta e variações de tema), `FieldColors.cs`, `InspectorSection.cs`, `PulseLamp.cs`, `ReferenceWindow.cs` (F1).
- Painéis: `LampPanel`, `LampMatrixControl`, `LampTextureProvider`, `AssemblyEditorPanel` + `AssemblySyntaxHighlighter`, `CpuRegsInspectorTab`, `RamInspectorTab`, `ProgramMemoryTab`, `PortsPeripheralsTab`, `FullStateTab`, `DatapathPanel`, `TraceBottomPanel`, `SimulatorSettings` (`user://settings.cfg`).
- `gpu_commands.json` (códigos provisórios da GPU), `textures/`, `export_presets.cfg.example`.

**`tests/Wwpu.Tests`** (xUnit): `SpecMatrixTests` (um teste por instrução, flag e modo), `AluTests`, `CpuA7Tests`, `CpuEdgeTests`, `IsaTests`, `AssemblerTests`, `DisassemblerAndHexTests`, `Gpu4BagpTests`, `SimulatorHostTests`, `NumberFormatterTests`, `ClockScaleTests`, `LampFitTests`, `WindowFitTests`, `InstructionCatalogTests`, `ComparisonTechniqueTests` (65.536 pares), `ExamplesTests` (todos os `examples/*.asm` montam e rodam), `SimulatorOptionsTests`.

**`scripts/`:** `check_ui_min_size.gd`, `ui_smoke.gd`, `check_ui_contrast.gd`, `export_desktop.sh`, `generate_lamp_textures.py`. **`examples/`:** 01 a 08 (08 = busca binária, variante Network). **`.github/workflows/`:** só "Release Windows" (roda os testes e gera o `.exe`; **não** roda a cada push).

**`docs/`:** `SPEC.md` (normativa), `DECISOES.md` (normativa; seção final = decisões do autor A1–A12), `AUDITORIA_INICIAL.md` (achados da etapa 1), `COMPILADOR.md` (projeto), `PROMPT_MESTRE.md` e `WWPU_Mini_Technical_Report.md` (originais, **parcialmente superados**), `AUDITORIA_M2.md` e `AUDITORIA_FINAL.md` (de antes deste ciclo; desatualizadas).

## 6. Fidelidade ao hardware: o que está implementado
Palavra de 16 bits, bit 0 = LSB: opcode `[4:0]`; A/porta/flag/modo `[7:5]`; B `[10:8]`; escrita D `[13:11]`; imediato/alvo do PC/endereço da RAM `[15:8]` (RAM usa 7 bits, `[14:8]`). `CFG` = modo `[7:5]` + estado `[8]`. Bits não usados são ignorados (e gravados como 0 pelo montador).
Detalhe das 23 instruções, flags e modos: `docs/SPEC.md` §2–§4 e a janela F1 (`InstructionCatalog`).

## 7. Decisões do autor (normativas; não "corrigir")
1. Codificação da palavra como acima (A1, A9, A10).
2. `BRC`: `1=PF 2=NF 3=ZF 4=!ZF 5=!OF 6=OF`; `0` e `7` nunca desviam.
3. `NF = PF E NÃO OF` (bit mais significativo e **não** carry).
4. O 9º bit (`OF`) é sempre 1 em `SUB`, `SUI`, `NAND`, `NOR`, `XNOR`. `ADD`/`ADI` guardam o carry real. `SafeMode` satura só `ADD`/`ADI`. Por isso **não existe "borrow"**: comparar bytes exige a técnica de `docs/COMPILADOR.md` §3.
5. `ZeroReg` desligado: `R0` captura todo resultado escrito no banco. Ligado: `R0` fixo em 0 (não lê, não escreve, não captura).
6. Assembly na ordem dos campos: `OUT porta, Rb`, `IN porta, Rd`, `BRC flag, alvo`, `JMP alvo`. Separador vírgula **ou espaço**; em `IN`/`OUT` o registrador pode ser `R7` ou só `7`. `BRC` aceita `1..6` ou `PF NF ZF NZF/!ZF NOF/!OF OF`.
7. Rede (documento oficial): `OUT 1` controle, `OUT 2` dado de rede, `OUT 3` IP, `OUT 6` índice de `STRX`/`LODX`; `IN 1` usuário, `IN 2` rede; mensagem de até 16 bytes terminada por `250`. O simulador **não** simula entrega de pacotes.
8. GPU: códigos provisórios `1..14` em `godot/gpu_commands.json` mantidos. `OUT 2..5` = `x1,x0,y1,y0`, `OUT 6` = comando, `IN 1` = retorno.
9. Confirmados como estão: Reset zera tudo menos a PM; `HLT` mantém o PC e só Reset retoma; `RomMode` vence `RCWCRAM`; PF/ZF olham o resultado bruto antes de saturar; opcodes 23–31 e `STRX`/`LODX` fora da Network agem como NOP com aviso. `DEC` **não existe** no ISA.
10. RAM de 128 bytes (endereço de 7 bits; indireto mascara com `& 0x7F`).
11. **V1 (futuro, não implementar):** pipeline de 4 estágios, opcode de 6 bits, palavra de 19 bits, 16 registradores. Evitar decisões que prendam o simulador à Mini (por isso o núcleo é separado da UI e a ISA vive em `Isa`/`InstructionCatalog`).

## 8. Histórico (mais recente primeiro dentro de cada grupo)
- **Rodada pós-auditoria (13/12):** `0ab7eed` log recolhido por padrão (tela de lâmpadas 10 → 18 px em 1280×720); `f1e3604` acúmulo de passos sem rajada; `984ac27` comentários de `Isa`/`LODX` na SPEC; `258ca0b` HANDOFF completo.
- **Documentação final:** `099a3e4` README/SPEC/DECISOES/AGENTS; `d1aea73` projeto do compilador.
- **Acessibilidade e referência:** `152c442` nomes acessíveis e dicas; `d180fa8` bordas do editor e do slider ≥ 3:1; `79245df` F9 = breakpoint; `9ac923f` janela F1; `6e21bb0` `InstructionCatalog`; `3134d2c` `check_ui_contrast.gd`.
- **Etapa 4b (visual):** `fd7888f` "sala de máquinas de redstone" (acento `#ff6b5e`, âmbar só nas lâmpadas, sem-serifa nos rótulos, tema próprio, lâmpada-pulso no topo, abas renomeadas CPU/RAM/Programa/Portas/Estado/Datapath).
- **Etapa 4a (núcleo/UI):** `8b3bf72`, `b85d4ec`, `5ba69be` (Main.cs 919 linhas → 4 parciais), `25b636c`, `8216380` (`RunBatch`/`StopReason`), `6eef0f8`, `ce52700` (`SimulatorHost` para o Core).
- **Etapa 3 (uso):** `743e95e` erro com coluna + breakpoint na margem + Ctrl+S; `5b069fb` exemplo 08; `9c5a8cd` "Até HLT/BP" sem congelar; `e92d0c1` tela 16×16 inteira (`LampFit`); `7bd719f` "Quis dizer…?".
- **Etapa 2 (fidelidade):** `6efb4a6` matriz de testes; `6e0e282` rede oficial; `072755c` sintaxe; `f034c41` codificação; `895f1c3` R0; `f70b5ac` NF e 9º bit; `7d6b1ad` BRC; `958a25e` janela cabe em 1280×720.
- **Etapa 1 e ficha:** `0c54ce7` auditoria; `4d31769` ficha e decisões do autor.
- **Antes do ciclo:** M0–M8 originais (`61e364a` … `4fe841c`), `64d49aa`, `cda01c3`, `502cb44` (janela se ajusta ao monitor, escala de UI), `abe3787` (workflow do `.exe`).

## 9. O que NÃO dá para testar aqui e como o usuário testa
Tudo abaixo precisa do **`.exe` do Windows**: GitHub → Actions → "Release Windows" → Run workflow (informar uma tag, ex.: `v1.1.0`) → baixar o `.zip` em Releases e abrir `WWPUMiniSimulator.exe` (deixar `textures/` e `gpu_commands.json` ao lado).
1. **Janela e DPI:** abrir em cada monitor/escala do Windows (100%, 125%, 150%). A janela deve ocupar ~92% da área útil, sem corte, e rolar se faltar espaço. `Ctrl +`/`Ctrl −`/`Ctrl 0` mudam a escala da UI.
2. **Diálogos nativos:** Abrir/Salvar (`Ctrl+S` sem arquivo abre "Salvar"; depois grava direto), arrastar `.asm`/`.hex` para a janela.
3. **Teclado → IN 2:** marcar a opção, clicar fora do editor e usar `W A S D T Y J K` (bits 0..7); conferir `IN 2` na aba Portas.
4. **Aparência:** fontes (a renderização no Windows pode diferir das capturas do Linux), foco visível ao navegar com Tab, janela F1 (`F1`/`Esc`), `F9` na linha do cursor.
5. **Áudio:** não existe áudio no simulador.
6. **Desempenho:** botão "Até HLT/BP" com `loop: JMP loop` deve voltar em menos de ~1 s.

## 10. Armadilhas já pisadas (Godot 4.7 / C#)
- `Viewport.push_input` quer coordenadas de **janela**: multiplicar por `root.get_final_transform()`.
- `FileDialog` é modal: dar `hide()` nele nos testes depois de `file_selected`, senão engole o próximo atalho.
- O nome do nó troca "." por "_" (aba "Portas & Perif." vira "Portas & Perif_"): use `SetTabTitle` para o título visível.
- Tema: variações com `SetTypeVariation(nome, base)` + `SetStylebox(item, nome, sb)`. `CheckBox` herda estilos de `Button` e precisa de ícones e estilos vazios próprios (ícones gerados com `Image.CreateEmpty`).
- `CodeEdit`: margem de breakpoints com `GuttersDrawBreakpointsGutter`, evento `BreakpointToggled`, `SetLineAsBreakpoint`. Quem manda é o `SimulatorHost` (endereços da PM); a margem é só reflexo (`SyncEditorBreakpoints`).
- Não nomear método de `Control` como `Position` (esconde a propriedade).
- Edição por script Python com `str.replace` exige trecho único: `SyncEditorBreakpoints();` aparece duas vezes em `Main.cs`.
- `AccessibilityName` e `TooltipText` existem em `Control` no GodotSharp 4.7.2 (usados nos controles sem rótulo).
- `AppendTraces` só cria linhas de UI para as últimas 1000: senão um laço infinito congela a interface.

## 11. Decisões em aberto e sugestões (esperam o aval do autor)
**Confirmar com o autor**
- `255` em `OUT 1` limpa `IN 1` e `IN 2`: é **hipótese** minha (as duas entradas de rede), marcada assim em `SPEC.md` §7b.
- Arquivos `.hex` salvos antes desta versão (layout antigo da palavra) **não valem**; já avisado no README. Se o autor tiver `.hex` antigos, regerar a partir do `.asm`.
- Comandos de GPU `1..14` continuam provisórios; `CHR`, `NMB`, `MBC`, `CCH`, `CCB`, `CNB`, `NMD` são stubs documentados.

**Observações da auditoria final (advisor, 13/12/2026; nenhum erro de CPU; nada disso foi alterado)**
- Breakpoints são guardados por **endereço da PM**: continuam valendo depois de remontar ou de carregar um `.hex` (`SimulatorHost.cs`, `AssembleAndLoad`/`LoadHex`). Depois de um `.hex` a margem do editor fica sem marcas e o F9 pede para montar (não há linhas), mas a aba Programa mostra e o lote ainda para neles. Depois de remontar com o código alterado, o endereço guardado pode cair em outra linha. É o comportamento herdado; decidir com o autor se remontar deve limpar ou deslocar os breakpoints.
- **Corrigido (`f1e3604`):** o acúmulo de passos do clock não era limitado quando os quadros ficavam lentos (rajada depois de uma pausa). Agora `ClockScale.TakeDueSteps` descarta o excedente além do teto por quadro (2 testes novos).
- **Avaliado e mantido:** a checagem de HLT/Debug no início de `Main._Process` fica (cobre o estado já parado antes do lote; o `RunBatch` só avisa "Debug" com nota no log). A frase "só as 10 da ALU atualizam flags; 0 e 7 nunca desviam" em `ReferenceWindow.cs` é texto fixo, mas o número 10 já é garantido por `InstructionCatalogTests.UpdatesFlags_IsTrueExactlyForTheTenAluInstructions`.
- **Observação visual:** em 1280×720 a barra de topo ocupa 3 linhas (o rótulo "Efetivo: 0 Hz" sozinho na terceira). Dá para fundir esse rótulo no estado ("Executando · 1998 Hz") e ganhar ~25 px; não feito (cosmético).
- Corrigidos nesta rodada (só texto): comentários de `Isa.cs` sobre o campo da porta (`[7:5]`, não `[10:8]`) e a linha do `LODX` na tabela de `SPEC.md` §2 (`Ra`, como na §5 e no código).

**Sugestões**
1. **Tela de lâmpadas em 16:9 (feito, `0ab7eed`):** com o log aberto, o ajuste automático escolhia 10 px por lâmpada em 1280×720 (a janela tem sempre 720 px lógicos de altura em 16:9). O log agora **começa recolhido**: 18 px em 1280×720 e 1366×768, 24 px em 1024×768. Atenção: quem já tem `user://settings.cfg` com `trace_expanded=true` continua com o log aberto até clicar em **Recolher** uma vez (a escolha fica salva). Os testes de interface expandem o log de propósito para o pior caso do "Até HLT/BP". Se o autor preferir o log aberto, basta voltar o padrão em `SimulatorSettings.TraceExpanded`.
2. **CI a cada push:** rodar `dotnet test` e os três scripts Godot no GitHub Actions (hoje só o workflow de release roda os testes).
3. **Painel "Problemas" ao vivo:** montar enquanto digita (com atraso) e mostrar erros sem apertar F5.
4. **"Executar até o cursor"** (Ctrl+F10) e breakpoint condicional.
5. **Registradores como fileiras de 8 lâmpadas** (adiado: o autor aceitou só acento vermelho, âmbar nas lâmpadas e sem-serifa).
6. **Botão "inserir exemplo"** na janela F1 (hoje o exemplo só é mostrado).
7. **`.gitignore` para `.uid`/`.import`** do Godot (ou decidir commitá-los; o Godot 4.4+ recomenda commitar os `.uid`).
8. **Compilador** (`docs/COMPILADOR.md`): linguagem tipo C com `u8`, projeto `src/Wwpu.Compiler` que **gera texto assembly** e reaproveita `Assembler`, `InstructionCatalog` e `SimulatorHost` para testar. As decisões que dependem do autor estão na seção 7 daquele documento. Ordem sugerida: lexer/parser → verificador de tipos → gerador de código → otimizações simples → botão "Compilar" na UI.

## 12. Como retomar
1. `git status --short` e `git log --oneline | head` (esperado: árvore limpa em `claude/project-thread-cnpzvf`).
2. Rodar a seção 4 inteira e comparar com os números acima.
3. Ler o pedido novo do autor; se mexer na especificação, parar e perguntar.
4. Teste vermelho antes da correção; um commit por assunto; atualizar este arquivo e os docs normativos que mudarem; `git push -u origin claude/project-thread-cnpzvf`.
5. Não abrir PR sem pedido. Responder em até 10 linhas, em português, dizendo o que foi rodado e o que ficou sem teste.
