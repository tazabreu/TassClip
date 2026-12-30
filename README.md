# TassClip 1.2

Copie no celular e cole no Windows 10/11 x64, e vice-versa, pela sua rede Tailscale. Aceita texto, fotos, capturas de tela e múltiplos arquivos. O aplicativo usa C# e Windows Forms. A página móvel está embutida no executável, pode ser instalada como app (PWA) na tela inicial e funciona no Safari e no Chrome. Licença [MIT](LICENSE).

## Instalação

Extraia `TassClip-1.2.0.zip`, saia da versão anterior pela bandeja e execute `TassClip-Setup.exe`. O instalador não é assinado. Para abrir sem instalar, execute `TassClip.exe`. O passo a passo com solução de problemas está no [guia](Guia.html).

## Como funciona

1. **Parear celular** detecta o Tailscale, oferece ativar o Serve na porta 8443 e mostra o QR sem digitar endereço. O código é de uso único, vale por dois minutos e se renova até cinco vezes enquanto a janela estiver aberta.
2. No celular, **Colar e enviar ao PC** manda o texto ou a imagem copiada. Imagens PNG e JPEG de até 50 megapixels também vão para o clipboard do Windows. Outros arquivos são salvos pelo histórico.
3. No PC, pressione **Ctrl+Shift+V** em qualquer janela (ou clique em **Enviar clipboard** / arraste até 20 arquivos para a janela). Os itens aparecem na fila do celular por até cinco minutos. Use **Ctrl+Alt+C** para abrir o histórico rapidamente.
4. Mantenha o PC acordado e conectado. O app escuta somente em `127.0.0.1:49361`. Não habilite Funnel. Use apenas aparelhos pessoais na sua rede privada.

## Novidades da 1.2

* **Atalhos globais no Windows**: `Ctrl+Shift+V` envia o clipboard atual ao celular sem abrir a janela; `Ctrl+Alt+C` traz o TassClip para frente.
* **Fila de múltiplos arquivos PC → Celular**: selecione ou arraste até 20 arquivos de uma vez no PC e receba todos em sequência no celular.
* **App móvel instalável (PWA) + barra de progresso**: manifesto, ícone dedicado para Tela de Início (iOS/Android), barra de progresso real de upload e histórico recente da sessão.
* **Miniaturas no histórico do PC**: pré-visualização instantânea de imagens e tamanho formatado dos arquivos.
* **Releases dinâmicos via GitHub Actions**: empacotamento automático para qualquer tag `v*`.

## Privacidade e limites

O histórico é volátil e comporta até 50 entradas ou 64 MiB em arquivos. Limpar cancela o envio pendente e não limpa o histórico do Windows. Máximo de 64 KiB por texto e 20 MiB por arquivo (até 20 arquivos na fila do PC). Não abra arquivos não confiáveis. Textos e imagens recebidos substituem o clipboard atual. A leitura livre do clipboard pelo celular vem desligada e se desliga ao sair. A chave fica no Windows com DPAPI e no armazenamento local do navegador pareado. Desconectar todos os celulares troca a chave e revoga os pareamentos. Não compartilhe QR, chave ou atalhos preenchidos. Não foi auditado para ambientes corporativos.

## Desenvolvimento

No Windows x64 com .NET Framework 4.8, execute `./Build.ps1` no PowerShell 5.1 ou 7. O script compila com `csc`, testa as janelas, os estados do Tailscale e as rotas em `127.0.0.1:49362` com dados simulados, empacota e calcula SHA-256. O fluxo de GitHub Actions publica automaticamente qualquer tag `v*` (ex.: `v1.2.0`) ou via disparo manual. `TassClip.exe --smoke PASTA` salva imagens das janelas. A consulta de versões no GitHub é opcional no instalador. Exclua o arquivo `check-updates` na pasta instalada para desligar a consulta.
