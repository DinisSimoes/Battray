<img src="docs/img/logo.png" width="96" alt="Ícone do Battray">

# Battray

**Português** · [English](README.en.md)

Mostra na bandeja do Windows a bateria do mouse **Logitech PRO X Superlight 2**, do teclado **AULA F75** e de **fones Bluetooth** de qualquer marca, sem precisar do G HUB nem do driver da AULA.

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
Superlight 2: 89% (descarregando)
AULA F75: 88% (descarregando)
Fone: não encontrado / sem resposta
```

## Dispositivos compatíveis

| Dispositivo | Conexão | USB (VID:PID) |
|---|---|---|
| Logitech PRO X Superlight 2 | receptor LIGHTSPEED | `046D:C547` |
| Logitech PRO X Superlight 2 | cabo USB | `046D:C094` |
| AULA F75 | dongle 2.4 GHz | `3554:FA09` |
| Fones e headsets Bluetooth | Bluetooth | qualquer marca |

O F75 só é lido com a chave em **2.4 GHz**. Os modos Bluetooth e cabo não são suportados. Outros modelos das mesmas marcas não foram testados.

O ícone do fone mostra a bateria que o próprio Windows guarda para aparelhos Bluetooth, a mesma de **Configurações > Bluetooth e dispositivos**. Funciona com qualquer fone que informe a bateria ao Windows. Com nenhum fone conectado, o ícone fica cinza. Com mais de um, vale o primeiro encontrado. A dica do ícone mostra o nome do fone.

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

**O ícone do fone fica cinza com o fone conectado.** Confira se o Windows mostra a bateria dele em Configurações > Bluetooth e dispositivos. Se o Windows não mostra, o fone não informa a bateria e o Battray também não consegue ler.

**Não vejo os ícones.** O Windows 11 esconde ícones novos na setinha `^`. Arraste-os para a barra de tarefas para deixá-los sempre visíveis.

## Documentação

- [Protocolo de bateria do AULA F75](docs/protocolo-aula-f75.md): como a leitura foi descoberta e o formato das mensagens.
- [Guia de desenvolvimento](docs/desenvolvimento.md): organização do código e como adicionar um dispositivo.

## Licença

[MIT](LICENSE). A leitura USB usa a biblioteca [HidSharp](https://www.nuget.org/packages/HidSharp), de licença Apache 2.0.

Projeto independente, sem vínculo com a Logitech ou a AULA. As marcas pertencem aos seus donos.
