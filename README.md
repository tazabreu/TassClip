# TassClip 1.0

Transfira texto, fotos, capturas de tela e arquivos entre iPhone e Windows 10/11 x64 pela sua rede Tailscale. O aplicativo usa C# e Windows Forms. A página móvel está embutida no executável. Licença [MIT](LICENSE).

## Instalação

Extraia TassClip-1.0.0.zip. Execute TassClip-Setup.exe para instalar no seu perfil, criar o atalho e iniciar com o Windows. O instalador não é assinado. Para abrir sem instalar, execute TassClip.exe. Feche a versão anterior na bandeja antes de atualizar. Veja o [guia](Guia.txt) para configurar Tailscale Serve e os Atalhos.

## Como funciona

1. Abra Parear iPhone e cole a URL HTTPS do Serve na porta 8443. Escaneie o QR no iPhone e abra no Safari. O código é de uso único e vale por dois minutos enquanto a janela estiver aberta.
2. Envie texto pelo navegador e cole no Windows. Para o sentido inverso, habilite a leitura pelo menu da bandeja. Apenas texto usa diretamente o clipboard.
3. Selecione uma foto, captura ou arquivo no iPhone. Salve pelo histórico do PC. No sentido inverso use Enviar arquivo no PC e Buscar arquivo do PC no iPhone. Uma seleção por vez, disponível para uma única busca em cinco minutos.
4. Mantenha o PC acordado e conectado. O app escuta somente em 127.0.0.1:49361. Não habilite Funnel. Use apenas aparelhos pessoais na sua rede privada.

## Privacidade e limites

O histórico é volátil e comporta até 50 entradas ou 64 MiB em arquivos. Salve itens importantes antes da remoção. Limpar cancela o envio pendente e não limpa o histórico do Windows. Máximo de 64 KiB por texto e 20 MiB por arquivo. Não abra arquivos não confiáveis. A chave fica no Windows com DPAPI e no armazenamento local do navegador pareado. Desconectar apaga a chave do navegador atual. Trocar chave no PC revoga todos os pareamentos. Não compartilhe QR, chave ou atalhos preenchidos. O serviço local processa uma transferência por vez e requer Content-Length. Não foi auditado para ambientes corporativos.

## Desenvolvimento

No Windows x64 com .NET Framework 4.8 e PowerShell 7, execute ./Build.ps1. O script compila com csc, testa a janela e as rotas em 127.0.0.1:49362 com dados simulados, empacota e calcula SHA-256. O fluxo de GitHub Actions publica a versão 1.0.0 por disparo manual ou tag v1.0.0. A consulta de versões no GitHub é opcional no instalador e a instalação é manual. Exclua o arquivo check-updates na pasta instalada para desligar a consulta.
