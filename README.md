<img src="docs/img/logo.png" width="96" alt="Ícone do Battray">

# Battray

**Português** · [English](README.en.md)

Mostra na bandeja do Windows a bateria do mouse **Razer DeathAdder V2 Pro**, do teclado **Logitech MX Keys** e do headset (**SteelSeries Arctis 9** ou **UGREEN HiTune Max5c**), sem precisar do Razer Synapse, do Logi Options+ nem do SteelSeries GG.

Fork de [dellabeneta/Battray](https://github.com/dellabeneta/Battray), que lia o Logitech PRO X Superlight 2 e o AULA F75. O código desses dois continua no projeto (`LogitechProvider.Superlight2()` e `AulaProvider`), só não está ligado na bandeja.

![Ícones da bandeja em cada estado](docs/img/tray-icons.png)

Cada dispositivo tem um ícone, e a cor indica o nível:

| Cor | Significado |
|---|---|
| Branco | acima de 50% |
| Amarelo | 21 a 50% |
| Vermelho | até 20% |
| Verde | carregando |
| Cinza | sem leitura |

## Como usar

- **Parar o mouse sobre o ícone:** mostra a porcentagem, o status e a legenda das cores.
- **Clicar com o botão esquerdo:** lê a bateria na hora. Sem clicar, a leitura acontece a cada 2 minutos.
- **Clicar com o botão direito:** abre o menu com a hora da última leitura, *Atualizar agora*, *Iniciar com o Windows* e *Sair*.

Há também uma versão de terminal, que lê uma vez e sai:

```
> Battray-cli.exe
DeathAdder: 18% (descarregando)
MX Keys: 50% (descarregando)
Arctis 9: 100% (carga completa)
```

## Dispositivos compatíveis

| Dispositivo | Conexão | USB (VID:PID) |
|---|---|---|
| Razer DeathAdder V2 Pro | dongle HyperSpeed | `1532:007D` |
| Razer DeathAdder V2 Pro | cabo USB | `1532:007C` |
| Logitech MX Keys | receptor Unifying | `046D:C52B` / `046D:C532` |
| Logitech MX Keys | receptor Bolt | `046D:C548` |
| Logitech MX Keys | Bluetooth | `046D:B35B` |
| SteelSeries Arctis 9 | dongle sem fios | `1038:12C0` |
| UGREEN HiTune Max5c | Bluetooth | — |

Testado com o DeathAdder V2 Pro pelo dongle e o MX Keys (tamanho normal, PT-PT) pelo receptor Unifying. O MX Keys informa a bateria por faixas (por exemplo 50%), não ao ponto percentual.

O headset tem um só ícone: mostra o Arctis 9 se estiver ligado, senão os UGREEN. Sem nenhum ligado, o ícone fica cinzento. A bateria dos UGREEN é a que o próprio Windows guarda para aparelhos Bluetooth (a de Definições > Bluetooth). Quando um aparelho USB ou Bluetooth é ligado ou desligado, o Battray lê tudo de novo após 3 segundos.

## Compilar

Você precisa do Windows 64 bits e do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/dellabeneta/Battray.git
cd Battray
dotnet publish Battray.Tray -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
dotnet publish Battray.Cli -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Use os executáveis da pasta `dist`. Para rodar em outro PC, instale nele o .NET 8 Desktop Runtime ou compile com `--self-contained true`, que gera um arquivo maior e sem dependências.

## Aviso do Windows ao abrir

Ao abrir os executáveis da página de Releases pela primeira vez, o Windows pode mostrar a mensagem **"O Windows protegeu o computador"**. Ela aparece porque os arquivos não têm assinatura digital.

O Battray é um projeto pequeno, feito para uso pessoal, e o custo de um certificado de assinatura não faria sentido para ele.

Para abrir mesmo assim, clique em **Mais informações** e depois em **Executar assim mesmo**. Se preferir não confiar em um executável pronto, o código está todo aqui e você pode compilar o seu, como explicado acima.

## Perguntas comuns

**Um ícone fica cinza logo depois do login.** O dispositivo provavelmente está dormindo ou o dongle ainda não respondeu. O Battray tenta de novo a cada 5 segundos, até 12 vezes, e depois a cada 2 minutos.

**O F75 para em 99% no cabo.** É como o teclado informa a carga. No nosso teste, ele só passou a 100% depois de tirar e recolocar o cabo.

**Não vejo os ícones.** O Windows 11 esconde ícones novos na setinha `^`. Arraste-os para a barra de tarefas para deixá-los sempre visíveis.

## Documentação

- [Protocolo de bateria do AULA F75](docs/protocolo-aula-f75.md): como a leitura foi descoberta e o formato das mensagens.
- [Guia de desenvolvimento](docs/desenvolvimento.md): organização do código e como adicionar um dispositivo.

## Licença

[MIT](LICENSE). A leitura USB usa a biblioteca [HidSharp](https://www.nuget.org/packages/HidSharp), de licença Apache 2.0.

Projeto independente, sem vínculo com a Logitech ou a AULA. As marcas pertencem aos seus donos.
