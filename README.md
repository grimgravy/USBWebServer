## USBWebServer

*Seu servidor web portátil, pronto em segundos.*

Most light weight local portable web server with Apache, PHP, MySQL and PHPMyAdmin for Windows on the Web. Just unzip enywhere (including USB flash drive), run and start using.

remembering that this is not my project. It is part of the original site that is in the description, I just updated it.

## Novo lançador (código-fonte em `launcher/`)

O executável original (`usbwebserver.exe`) veio de terceiro e o
código-fonte dele não estava disponível — só os componentes (Apache,
PHP, MySQL e phpMyAdmin) eram atualizados aqui. Agora o projeto tem um
**lançador próprio, feito do zero em C#** (Windows Forms, .NET
Framework 4.8, sem dependências externas), com o código-fonte aberto
na pasta [`launcher/`](launcher/):

- Janela em português no estilo do USBWebserver original (moldura
  azul-marinho, botões Root dir/Localhost/PHPMyAdmin à esquerda e barra
  lateral Geral/Apache/Mysql/Configurações/Sobre), com status dos
  servidores, iniciar/parar cada um (ou os dois juntos) e tela de
  configurações para portas e pasta raiz.
- Lê as portas de `settings/usbwebserver.ini` e gera as configurações
  a partir dos modelos da pasta `settings/`, então continua portátil:
  funciona de qualquer pasta ou pendrive.
- Minimizar manda a janela para a bandeja do sistema (segundo plano),
  com os servidores continuando rodando; fechar no X para os dois
  servidores antes de sair.
- Ícone próprio de gabinete de computador (torre de PC azul com botão
  de ligar verde aceso), gerado pelo script `launcher/gerar-icone.py`.

Para compilar: abra `launcher/USBWebServer.csproj` no Visual Studio
2022 e compile em **Release**, ou dê dois cliques em
`launcher/compilar.bat` (usa o `csc.exe` do .NET Framework 4.8, sem
precisar do Visual Studio). O `USBWebServer.exe` gerado vai na raiz
desta pasta, ao lado de `apache2`, `mysql`, `php`, `phpmyadmin`,
`root` e `settings`. O passo a passo completo está em
[`launcher/README.md`](launcher/README.md).

## App Error

[Microsoft Visual C++ Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170)

[NET Framework](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)
## Database Access

1. Login: root
1. Password: usbw

## Change log

* Change: Set default port from 8080 to 80
* Change: Set default MySQL port from 3307 to 3306

## version

* Update: Apache version - 2.4.65
* Update: PHP versions - 8.4.12 
* Update: PHPMyAdmin version - 5.2.3
* Update: MySQL version - 8.0.41

## Official Web Site

[![Electronic](https://www.usbwebserver.net/images/upload/icons/electronic/publishing_black.svg)](https://www.usbwebserver.net/webserver/)
