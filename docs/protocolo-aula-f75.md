# Protocolo de bateria do AULA F75 (2.4 GHz)

**Português** · [English](aula-f75-protocol.md)

Não encontramos documentação oficial deste protocolo. O que está aqui foi observado em **um** teclado F75, capturando o tráfego USB do driver oficial, e pode variar em outros modelos ou versões de firmware.

## Onde ler

| Item | Valor |
|---|---|
| Dongle | `3554:FA09` |
| Coleção HID | usage page `0xFF02`, usage `0x0002` |
| Relatório | ID `0x13`, 20 bytes, entrada e saída |
| Último byte | soma dos 19 anteriores, módulo 256 |

## Pedir a bateria

Envie este relatório de saída:

```
13 05 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 19
```

O teclado responde com duas mensagens. A primeira identifica o dispositivo:

```
13 05 01 00 0A 03 00 00 00 03 C2 01 00 00 00 00 00 00 00 EC
```

A segunda traz a bateria:

```
13 0A 01 00 04 05 60 01 00 00 00 00 00 00 00 00 00 00 00 88
                  │  └─ estado
                  └──── porcentagem (0x60 = 96%)
```

| Byte | Conteúdo |
|---|---|
| 0 | ID do relatório, `0x13` |
| 1 | tipo da mensagem, `0x0A` |
| 4 e 5 | `04 05` na mensagem de bateria |
| 6 | porcentagem, de 0 a 100 |
| 7 | estado: o bit `0x10` aparece com o cabo conectado |
| 19 | soma de verificação |

O mesmo tipo `0x0A` também chega com `04 02` nos bytes 4 e 5, em torno dos momentos em que o cabo é mexido. Por isso, confira os bytes 4 e 5 antes de ler a porcentagem.

## Comportamentos observados

- **No cabo, com a chave em 2.4 GHz,** o teclado envia a bateria sozinho a cada 24 segundos, aproximadamente.
- **Sem cabo,** não vimos envio espontâneo em 45 segundos de escuta. É preciso pedir.
- **A carga para em 99%** e só passou a 100% depois de tirar e recolocar o cabo.
- **Fn + B** mostra o nível nas teclas numéricas, mas não gera tráfego no dongle.
- **Depois de um tempo parado,** o teclado pode não responder até ser usado de novo.

## O que ainda não sabemos

- O significado dos outros bits do byte 7. Vimos `0x01` sem cabo, e `0x10`, `0x01` e `0x11` durante a carga.
- O comando `13 07 01 ... 1B`, que o driver envia antes do `05`. A resposta foi `13 07 01 00 01 01 ... 1D`. Ele não é necessário para ler a bateria.
- O relatório de recurso `0x06`, na usage page `0xFF04`. Um de seus bytes parecia a bateria, mas não mudou durante a carga.

A implementação está em [AulaProvider.cs](../Battray.Core/Providers/AulaProvider.cs).
