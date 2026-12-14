# Testes do WWPU Mini em três linguagens

O WWPU executa os arquivos `.asm`. No computador, `testes.c` e `testes.py` calculam as mesmas respostas e conferem os valores esperados. Você pode começar só com o simulador.

## 1. Primeiro teste em Assembly

1. Extraia o ZIP. Se estiver usando o repositório, vá a `examples/kit`.
2. Abra o simulador. Se estiver usando o código-fonte, instale o SDK .NET 8, rode `dotnet build WwpuMiniSimulator.sln` na raiz, importe `godot/project.godot` no Godot 4.7.2 .NET e pressione **F5** no Godot.
3. Selecione a variante **Normal** e a base **Decimal**. Desmarque **Teclado → IN 2**. Remova breakpoints ativos na aba **Programa (PM)**.
4. Arraste `01_multiplicacao.asm` para a janela ou use **Abrir**. A abertura já monta e carrega. Se colar o código no editor, clique em **Montar + Carregar**.
5. Clique em **Até HLT/BP**. Em **Estado completo**, procure a coluna **Dec**. Confira **Halted = 1**, **Ciclos = 26**, **OUT 1 = 42** e **OUT 2 = 0**. O programa soma 7 seis vezes e lê o produto de `RAM[0]`.
6. Para entender o laço, pressione **Ctrl+R** e avance com **F10**. Depois de quatro passos, R3 deve valer 7. Cada volta acrescenta 7 e desconta 1 de R2.

## 2. Repita com os demais programas

Selecione a variante antes de abrir cada arquivo. Use **Até HLT/BP** e compare as duas saídas em decimal. Em todos os casos, espere **Halted = 1** ao final.

| Programa | Variante | OUT 1 | OUT 2 | Ciclos | O que observar |
|---|---|---:|---:|---:|---|
| [01_multiplicacao.asm](01_multiplicacao.asm) | Normal | 42 | 0 | 26 | Produto e contador final |
| [02_overflow.asm](02_overflow.asm) | Normal | 44 | 255 | 9 | 200 + 100 em 8 bits e com SafeMode |
| [03_fibonacci.asm](03_fibonacci.asm) | Normal | 55 | 89 | 56 | F(10) e F(11), começando por 0 e 1 |
| [04_entradas.asm](04_entradas.asm) | Normal | 27 | 19 | 7 | IN 1 = 20, IN 2 = 7. Soma e XOR |
| 04 extra, mesmo arquivo | Normal | 0 | 254 | 7 | IN 1 = 255, IN 2 = 1. Soma e XOR |
| [05_debug.asm](05_debug.asm) | Normal | 41 | 42 | 7 | Valor antes e depois do incremento |
| [06_gpu_x.asm](06_gpu_x.asm) | GPU | 32 | 224 | 2133 | X de 16 × 16, pixels acesos e apagados |
| [07_network.asm](07_network.asm) | Network | 165 | 90 | 11 | Byte lido e inversão de seus oito bits |

### Casos com ajuste especial

- **04** — Depois de carregar, abra **Portas & Perif.**. Digite 20 em IN 1 e 7 em IN 2. Confirme cada campo com Enter. Execute. Para o extra, use **Ctrl+R**, digite 255 e 1 e execute de novo. Reiniciar ou montar zera as entradas. A operação XOR liga os bits que diferem entre os dois valores.
- **05** — Clique em **Até HLT/BP**. A CPU pausa no ciclo 1 com Debug ligado. Outro clique deve manter o ciclo 1. Pressione **F10** duas vezes. No ciclo 2, R1 vale 41. No ciclo 3, Debug desliga. Clique em **Até HLT/BP** para terminar no ciclo 7.
- **06** — Selecione **GPU** e escala **1×1**. A tela deve mostrar as duas diagonais. O programa consulta os 256 pixels do buffer e conta quantos estão ligados e desligados. Use **Até HLT/BP** para evitar a espera do clock de tempo real.
- **07** — Selecione **Network**. Em **Portas & Perif.**, deixe o switch virtual desligado e o modo indireto em **OUT 6 (padrão hardware)**. O endereço 133 usa os sete bits inferiores e vira 5. Confira `RAM[0x05] = 165` na coluna **Dec**. Este caso testa a memória indireta da variante, sem enviar pacotes.

## 3. Execute as referências em C e Python

Abra o terminal na pasta que contém [testes.py](testes.py) e [testes.c](testes.c). No repositório, partindo da raiz, use `cd examples/kit`. Os programas são independentes. Use Python 3.8 ou mais recente e um compilador C11. Não há bibliotecas extras.

**Windows, PowerShell com Python e GCC do MinGW-w64**

```powershell
py -3 testes.py
gcc -std=c11 -Wall -Wextra testes.c -o testes.exe
.\testes.exe
```

Se o comando `py` não estiver disponível, tente `python testes.py`. Com MSVC, abra o terminal de desenvolvedor do Visual Studio e use `cl /std:c11 /W4 testes.c` e depois `.\testes.exe`.

**Linux ou macOS, terminal com GCC ou Clang**

```sh
python3 testes.py
cc -std=c11 -Wall -Wextra testes.c -o testes
./testes
```

Cada referência imprime **oito linhas com OK** e retorna código 0 quando acerta tudo. Compare os pares com a tabela e com o simulador. As referências calculam os resultados. A pausa em Debug e o desenho na tela são verificados no próprio WWPU.

## 4. Verificação automática do Assembly no repositório

Com o SDK .NET 8, rode na pasta da solução, fora de `examples/kit`.

```sh
dotnet test WwpuMiniSimulator.sln --filter FullyQualifiedName~Kit_ConfereSaidas
```

Espere oito casos aprovados. O teste monta os sete arquivos, aplica as duas combinações do 04, executa o núcleo até HLT e confere as saídas, os 256 pixels da tela e a posição 5 da RAM em Network. Para conferir a pausa do controle de execução, siga os passos do 05 na interface.
