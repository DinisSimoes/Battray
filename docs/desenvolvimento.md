# Guia de desenvolvimento

**Português** · [English](development.md)

## Organização

| Pasta | Conteúdo |
|---|---|
| `Battray.Core` | leitura da bateria, com uma classe por fabricante |
| `Battray.Tray` | aplicativo de bandeja (WinForms) |
| `Battray.Cli` | versão de terminal |
| `assets` | ícone do programa e o gerador dele (`IconGen`) |

A versão, a empresa e os direitos autorais dos executáveis ficam em `Directory.Build.props`.

## Adicionar um dispositivo

1. Crie em `Battray.Core/Providers` uma classe que implemente `IBatteryProvider`. O método `ReadBattery()` devolve a porcentagem e o status, ou `null` se o dispositivo não responder.
2. Inclua a classe na lista `devices` de `Battray.Tray/TrayContext.cs` e na lista `providers` de `Battray.Cli/Program.cs`.
3. Se não for mouse nem teclado, desenhe um ícone novo em `Battray.Tray/DeviceIcons.cs`.

`ReadBattery()` roda fora da thread da interface e pode levar alguns segundos. O Windows limita a dica do ícone a 127 caracteres, e a legenda já ocupa boa parte disso, então prefira nomes curtos.

## Leitura do Superlight 2

O mouse usa o protocolo HID++ 2.0 da Logitech, com relatórios `0x11` de 20 bytes:

1. A função 0 do recurso raiz informa em que índice está o recurso `0x1004` (Unified Battery).
2. A função 1 desse recurso devolve a porcentagem e o status de carga.

O índice do dispositivo é `1` pelo receptor e `0xFF` pelo cabo. Cada pedido usa um *software id* diferente. Sem isso, uma resposta atrasada pode ser confundida com a do pedido seguinte e gerar uma porcentagem errada.

Para ver as mensagens trocadas com o mouse:

```powershell
$env:BATTRAY_DEBUG = '1'
dotnet run --project Battray.Cli
```

## Leitura dos fones Bluetooth

O fone não usa protocolo de fabricante. O Windows guarda a bateria de aparelhos Bluetooth na propriedade `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2` de um dos nós `BTHENUM` do aparelho, em geral o do perfil Hands-Free. O `BluetoothBatteryProvider` lê essa propriedade pela SetupAPI.

O valor continua guardado depois que o fone é desconectado. Por isso o fone só conta como conectado quando existe uma saída de áudio (classe `AudioEndpoint`) presente no mesmo contêiner de dispositivo (`ContainerId`).

Além da leitura a cada 2 minutos, a bandeja recebe `WM_DEVICECHANGE` e lê tudo de novo 3 segundos depois de um dispositivo USB ou Bluetooth ser conectado ou desconectado.

## Ícones

Os ícones da bandeja são desenhados em uma grade de 16×16, porque é esse o tamanho deles com a tela em 100% de escala. Para gerar uma imagem com todos os estilos e estados:

```powershell
dotnet build Battray.Tray
.\Battray.Tray\bin\Debug\net8.0-windows\Battray.exe --preview-icons preview
```

Para gerar de novo a imagem do README (`docs/img/tray-icons.png`), com todos os dispositivos em cada cor:

```powershell
.\Battray.Tray\bin\Debug\net8.0-windows\Battray.exe --readme-image docs\img\tray-icons.png
```

Para gerar de novo o ícone do programa, rode `dotnet run` dentro de `assets/IconGen`.

## Antes de publicar

Feche o Battray que estiver aberto, porque o Windows não deixa sobrescrever um executável em uso. A compilação também deixa uma cópia do programa em `Battray.Tray/bin/Release`; crie atalhos apenas para a versão da pasta `dist`.
