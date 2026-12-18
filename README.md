<!-- Os SVGs em assets/readme/ são gerados por assets/readme/gerar_assets.py: rode "python assets/readme/gerar_assets.py" depois de mexer nos ícones. -->

<a id="topo"></a>
<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./assets/readme/hero-dark.svg" />
  <img alt="Bateria Mouse e Teclado: a bateria do mouse e do teclado sem fio ao lado do relógio do Windows." src="./assets/readme/hero-light.svg" width="100%" />
</picture>

<br />
<br />

<a href="https://github.com/jeffsilva03/BateriaMouseTeclado/releases/latest"><img alt="Baixar" src="https://img.shields.io/badge/BAIXAR-Windows%2010%20%2F%2011-2379E8?style=for-the-badge&logo=windows&logoColor=white" /></a>
<img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-7C5CFF?style=for-the-badge&logo=dotnet&logoColor=white" />
<img alt="C#" src="https://img.shields.io/badge/C%23-WinForms-14B8A6?style=for-the-badge&logo=sharp&logoColor=white" />
<a href="./LICENSE"><img alt="Licença MIT" src="https://img.shields.io/badge/LICEN%C3%87A-MIT-22C55E?style=for-the-badge" /></a>

<br />
<br />

<a href="#porque">Por que existe</a> &nbsp;·&nbsp;
<a href="#cores">Cores</a> &nbsp;·&nbsp;
<a href="#instalar">Instalar</a> &nbsp;·&nbsp;
<a href="#usar">Usar</a> &nbsp;·&nbsp;
<a href="#por-dentro">Por dentro</a> &nbsp;·&nbsp;
<a href="#compilar">Compilar</a> &nbsp;·&nbsp;
<a href="#duvidas">Dúvidas</a>

</div>

<br />

<a id="porque"></a>
## Por que existe

Uso um mouse **Redragon Neva** e um teclado **Redragon K524RGB-PRO**, os dois sem fio. Nenhum deles avisa direito quando a bateria tá acabando, e o programa da Redragon nem mostra a bateria. Resultado: o mouse morria no meio do jogo.

Então fiz um app pequeno que fica **encostado na barra de tarefas, do lado do relógio**, mostrando a porcentagem dos dois o tempo todo, com uma cor que já diz se tá tudo bem. E já que tava ali, ele também mostra **qualquer fone, controle ou outro aparelho Bluetooth** que estiver conectado: conectou, aparece; desconectou, some. Não precisa de driver nem do programa do fabricante, e ele só **lê** a bateria: nunca mexe em DPI, LED ou configuração.

<div align="center">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./assets/readme/fluxo-dark.svg" />
  <img alt="O mouse é lido pelo receptor USB 2.4 GHz; teclado e fone, pelo Bluetooth do Windows; o controle, direto pelo relatório DualShock 4; tudo aparece na barrinha." src="./assets/readme/fluxo-light.svg" width="100%" />
</picture>
</div>

<a id="cores"></a>
## O que cada cor quer dizer

<div align="center">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./assets/readme/cores-dark.svg" />
  <img alt="Verde de 70 a 100%, amarelo de 30 a 69%, vermelho abaixo de 30%, azul carregando e cinza sem leitura." src="./assets/readme/cores-light.svg" width="100%" />
</picture>
</div>

| Cor | Quando aparece |
|---|---|
| 🟢 Verde | de 70 a 100% |
| 🟡 Amarelo | de 30 a 69% |
| 🔴 Vermelho | abaixo de 30% |
| 🔵 Azul | carregando (o mouse e o controle informam isso) |
| ⚪ Cinza | sem leitura: aparelho desligado, longe ou dormindo há mais de 30 min |

<a id="instalar"></a>
## Instalar

1. Baixe o `Battray-Redragon-Windows.zip` na página de [**Releases**](https://github.com/jeffsilva03/BateriaMouseTeclado/releases/latest).
2. Extraia numa pasta qualquer (por exemplo `Documentos\Bateria`).
3. Abra o **`Battray.exe`**. Não precisa instalar nada, nem o .NET: já vem tudo dentro.

> [!NOTE]
> Na primeira vez o Windows pode mostrar **"O Windows protegeu o computador"**. Isso acontece porque o executável não tem assinatura digital (que é paga). Clique em **Mais informações → Executar assim mesmo**. Se preferir, o código tá todo aqui e dá pra [compilar você mesmo](#compilar).

Pra abrir junto com o Windows: botão direito na barrinha → **Iniciar com o Windows**.

<a id="usar"></a>
## Usar

<details open>
<summary><b>A barrinha ao lado do relógio</b></summary>
<br />

| Ação | O que acontece |
|---|---|
| Passar o mouse por cima | mostra o nome e a porcentagem de cada aparelho |
| Clicar | lê a bateria na hora (sem clicar, lê sozinho a cada 2 minutos) |
| Arrastar | muda a barrinha de lugar, e a posição fica salva |
| Botão direito | menu com *Atualizar agora*, *Iniciar com o Windows*, *Barrinha ao lado do relógio* e *Sair* |

Some sozinha quando um jogo ou vídeo tá em tela cheia, e volta quando você sai.

</details>

<details>
<summary><b>Prefere ícones na bandeja?</b></summary>
<br />

Desmarque **Barrinha ao lado do relógio** no menu. Aí cada aparelho ganha dois ícones na bandeja: o desenho dele e a porcentagem do lado.

O Windows 11 esconde ícones novos atrás da setinha `^` e não deixa um programa se fixar sozinho. Pra deixar sempre visível, arraste os ícones da setinha pra barra, ou vá em **Configurações → Personalização → Barra de tarefas → Outros ícones da bandeja do sistema** e ligue os do *Battray*.

</details>

<details>
<summary><b>Fones, controles e outros aparelhos Bluetooth</b></summary>
<br />

Não precisa configurar nada nem dizer o modelo. A cada 10 segundos o app pergunta ao Windows quais aparelhos Bluetooth estão **conectados** e têm bateria, e mostra cada um com um desenho do tipo dele (fone, controle, teclado, mouse ou uma pilha, quando não dá pra saber).

A regra é simples: **se o Windows mostra a porcentagem em *Configurações → Bluetooth e dispositivos*, o app também mostra.** Se lá não aparece, é porque o aparelho não manda a bateria pelo jeito padrão. É o caso dos **controles de PS4** (e dos clones que aparecem como "Wireless Controller"): pra eles o app tem um leitor próprio, que pega o nível direto do controle.

</details>

<details>
<summary><b>Teclado K524: use no modo Bluetooth</b></summary>
<br />

No receptor USB 2.4 GHz, o K524RGB-PRO **não informa a bateria**: testei o protocolo do chip (Semico `1A2C:8FFF`), fiquei escutando o receptor enquanto digitava, e até o programa oficial da Redragon só tem as abas de luz e sistema.

No **Bluetooth** ele informa: pareie o teclado (ele aparece como **"BT5.0 Keyboard"**) e o Windows passa a receber o nível. O app lê esse mesmo número que aparece em *Configurações → Bluetooth e dispositivos*.

</details>

<details>
<summary><b>Diagnóstico (quando algo fica cinza)</b></summary>
<br />

Rode o `diagnostico.bat` que vem no zip. Ele:

- lista todos os dispositivos USB/HID e os aparelhos Bluetooth com bateria;
- tenta cada protocolo conhecido e mostra o que respondeu;
- se o teclado não responder, escuta o receptor por 25 s enquanto você digita;
- salva tudo em `battray-diagnostico.txt`, na mesma pasta.

O arquivo não tem dado pessoal, só os IDs dos receptores e as mensagens trocadas com eles.

</details>

<a id="por-dentro"></a>
## Por dentro

A Redragon não fabrica os chips dos receptores: cada modelo sai com o de um fornecedor, e cada fornecedor pede a bateria de um jeito. Por isso o app procura em todos os receptores conectados e tenta os protocolos que já se conhecem em modelos Redragon:

| Família do chip | Receptor (VID) | Modelos Redragon | Como pede a bateria |
|---|---|---|---|
| **Compx** | `3554` | **Neva** ✅, M916 Pro, M913, G49 | relatório `08 04`, checksum `0x55 − soma` |
| Areson | `25A7` | M913 Impact Elite, M915RGB-WL, M808-KS | feature `08 04` (GetPower), nível em dezenas |
| Evision | `320F` | K1NG M999 | relatório `04 … 1A` |
| Sinowealth | `258A` | M602-KS, M690 Pro | feature `05 90` |
| BY | `3554` (FA09…) | Horus Pro K618, K673 | relatório `13 4A` |
| Semico | `1A2C` | K524RGB-PRO ❌ (não responde no 2.4G) | `AA 55 CC 33 0E` |
| **Bluetooth** | — | **K524RGB-PRO** ✅, fones, controles... | o nível que o Windows já guarda (Battery Service `0x180F` / Hands-Free) |
| **DualShock 4** | `054C` ou clone "Wireless Controller" | controles de PS4 e clones ✅ | pede o feature `0x05` e lê o byte de bateria do relatório `0x11` |

Um detalhe que fez diferença: o mouse **dorme** depois de um tempo parado, e aí o receptor responde "desconectado". Em vez de deixar o ícone cinza, o app repete a última leitura boa por até 30 minutos.

<details>
<summary><b>Organização do código</b></summary>
<br />

```
Battray.Core/
  Redragon/Hid.cs          lista as coleções HID (VID, PID, página de uso, tamanhos de relatório)
  Redragon/Protocols.cs    um protocolo por família de chip (Compx, Areson, Evision, Sinowealth, BY, Semico)
  Redragon/Scanner.cs      tenta todos e escolhe o mouse e o teclado
  Providers/BluetoothBatteryProvider.cs   lê o nível que o Windows guarda dos aparelhos Bluetooth (SetupAPI)
  Providers/Ds4BatteryReader.cs           lê a bateria de controles estilo DualShock 4 direto do controle
Battray.Tray/
  TaskbarWidget.cs         a barrinha ao lado do relógio
  TrayContext.cs           ícones da bandeja, menu, leituras a cada 2 min
  DeviceIcons.cs           desenhos 16×16 (mouse, teclado, fone, controle, pilha) + regra das cores
Battray.Cli/
  Program.cs               versão de terminal e o --diagnostico
assets/readme/             imagens deste README (gerar_assets.py)
```

Pra ver as mensagens trocadas com os receptores: `set BATTRAY_DEBUG=1` e rode o `Battray-cli.exe`.

</details>

<a id="compilar"></a>
## Compilar

Precisa do Windows 64 bits e do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/jeffsilva03/BateriaMouseTeclado.git
cd BateriaMouseTeclado
dotnet publish Battray.Tray -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o dist
dotnet publish Battray.Cli  -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o dist
```

Os executáveis ficam em `dist\`. Feche o app antes de compilar de novo, porque o Windows não deixa sobrescrever um `.exe` aberto.

<a id="duvidas"></a>
## Dúvidas

<details>
<summary><b>Funciona com outro mouse ou teclado Redragon?</b></summary>
<br />

Provavelmente, se ele usar um dos chips da tabela de [Por dentro](#por-dentro). Rode o `diagnostico.bat`: se aparecer uma linha "Mouse: xx%" ou "Keyboard: xx%", funciona. Se não, o arquivo gerado mostra qual chip ele usa, e aí dá pra adicionar.

</details>

<details>
<summary><b>O teclado mostra a porcentagem mas não fica azul quando carrega.</b></summary>
<br />

No Bluetooth o teclado (e o fone) mandam só o nível, não se estão carregando. O mouse e o controle mandam as duas coisas.

</details>

<details>
<summary><b>A barrinha ficou em cima de outra coisa.</b></summary>
<br />

É só arrastar pra outro ponto da barra de tarefas. A posição fica salva.

</details>

## Créditos

Este projeto nasceu como uma adaptação do [Battray](https://github.com/dellabeneta/Battray), que mostra a bateria de um Logitech e de um AULA na bandeja. Os formatos dos protocolos foram levantados a partir de documentação pública de projetos como o [Wireless-Device-Battery-Monitor](https://github.com/krisgfx9/Wireless-Device-Battery-Monitor), o [m913-ctl](https://github.com/Qehbr/m913-ctl) e o driver `hid-kysona` do Linux. O acesso USB usa a biblioteca [HidSharp](https://www.nuget.org/packages/HidSharp) (Apache 2.0).

Licença [MIT](./LICENSE). Projeto independente, sem vínculo com a Redragon.

<br />

<div align="center">

Feito por **Jefferson Silva**

<a href="https://devjeffsilva.com.br">Portfólio</a> &nbsp;·&nbsp;
<a href="https://www.linkedin.com/in/jefferson-jsilva/">LinkedIn</a> &nbsp;·&nbsp;
<a href="https://github.com/jeffsilva03?tab=repositories">Outros projetos</a> &nbsp;·&nbsp;
<a href="#topo">Voltar ao topo ↑</a>

</div>
