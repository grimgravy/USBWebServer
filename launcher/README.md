# Lançador novo do USBWebServer (C#)

Este é um lançador novo, feito do zero em C# (Windows Forms, .NET Framework 4.8,
sem dependências externas), para substituir o `usbwebserver.exe` original —
aquele cujo código-fonte não temos, porque veio de terceiro e só os
componentes (Apache, PHP, MySQL, phpMyAdmin) foram atualizados.

Ele faz o mesmo papel do original:

- Lê as portas de `settings/usbwebserver.ini`.
- Gera `apache2/conf/httpd.conf`, `php/php.ini` e `mysql/my.ini` a partir dos
  modelos da pasta `settings/`, trocando `{path}`, `{port}` e `{rootdir}` pelo
  caminho atual da pasta. Por isso continua portátil: funciona de pendrive e
  de qualquer pasta.
- Inicia e para o Apache (`apache2/bin/httpd_usbwv8.exe`) e o MySQL
  (`mysql/bin/mysqld_usbwv8.exe`) escondidos, mostrando o status de cada um.
- Tem botões para abrir o `localhost` e o phpMyAdmin no navegador.
- Minimizar manda a janela para a bandeja do sistema (segundo plano),
  com os servidores continuando rodando.
- Ao fechar a janela (botão X), para os dois servidores antes de sair.

Login do MySQL / phpMyAdmin: usuário **root**, senha **usbw**.

## Visual no estilo do original

A janela foi redesenhada para ficar parecida com a do USBWebserver
original, sem mudar o funcionamento:

- Moldura e cabeçalho azul-marinho, com o nome **USBWebserver** em
  branco no topo e o ícone de gabinete ao lado.
- Área central branca. Na página **Geral**, botões azul-marinho
  empilhados à esquerda — **Root dir** (abre a pasta `root` no
  Explorer), **Localhost**, **PHPMyAdmin** e **GitHub do projeto**
  (no original o quarto botão levava ao site; aqui leva ao
  repositório) —, ilustração de servidor com globo no centro,
  status/portas dos servidores e botões **Iniciar tudo** /
  **Parar tudo** embaixo.
- Barra lateral azul à direita, como no original: **Geral**,
  **Apache** e **Mysql** (com selo **✓** verde quando rodando),
  **Configurações** e **Sobre**. Clicar troca a página central:
  - **Apache** / **Mysql**: status, porta e Iniciar/Parar de cada um.
  - **Configurações**: troca a porta do Apache, a porta do MySQL e a
    pasta raiz, gravando em `settings/usbwebserver.ini`. Vale na
    próxima inicialização dos servidores (com servidor rodando, feche
    e abra o lançador de novo).
  - **Sobre**: slogan *"Seu servidor web portátil, pronto em
    segundos"*, versões dos componentes, login e crédito ao projeto
    original.
- Rodapé com `www.UsbWebserver.net` e botão **Registro de mensagens**,
  que abre/fecha o registro (ele também abre sozinho quando dá erro).
- Ícone de gabinete de computador (torre de PC azul com botão de
  ligar verde aceso) — ele vira o ícone do executável e da janela.
  Os arquivos binários do ícone (`usbwebserver.ico` e a prévia
  `usbwebserver-icon.png`) não ficam no repositório: eles são gerados
  pelo script `gerar-icone.py` (veja "Ícone (opcional)" abaixo). Sem
  gerar o ícone, o projeto compila do mesmo jeito, só fica com o ícone
  padrão do Windows.

## Minimizar para a bandeja (segundo plano)

- Ao **minimizar** a janela (botão **–**), ela some da barra de tarefas
  e fica só na bandeja do sistema, perto do relógio, com o ícone do
  gabinete. O Apache e o MySQL **continuam rodando** normalmente.
  Na primeira vez aparece um balãozinho avisando disso.
- Para reabrir, **clique duas vezes** no ícone da bandeja, ou clique
  com o botão direito e escolha **Abrir**.
- No menu do botão direito também dá para **Iniciar tudo**, **Parar
  tudo** e **Reiniciar tudo** sem abrir a janela, além dos submenus
  **Apache** e **MySQL**, cada um com **Iniciar**, **Parar** e
  **Reiniciar** só daquele servidor. Reiniciar para o servidor
  (aguardando a parada completa) e sobe de novo; se ele já estiver
  parado, o Reiniciar simplesmente inicia. As páginas **Apache** e
  **Mysql** da janela também ganharam botão **Reiniciar**. Passando o
  mouse sobre o ícone, ele mostra se o Apache e o MySQL estão rodando
  ou parados.
- Atenção à diferença: **minimizar** só esconde a janela na bandeja.
  Já o botão **X** (ou **Sair** no menu da bandeja) **encerra o
  programa de verdade**, parando os dois servidores antes de sair,
  como sempre foi.

> Atenção às portas: o lançador respeita o que estiver em
> `settings/usbwebserver.ini`. No repositório hoje esse arquivo está com
> Apache na **8080** e MySQL na **3307**, embora o README do projeto fale em
> 80 e 3306. Se quiser 80/3306, edite o ini antes de abrir o lançador
> (lembrando que a porta 80 pode pedir permissão de administrador e pode
> estar ocupada por outro programa).

## Arquivos

| Arquivo | O que é |
| --- | --- |
| `USBWebServer.csproj` | Projeto para abrir no Visual Studio |
| `Program.cs` | Ponto de partida (impede abrir duas vezes) |
| `MainForm.cs` | A janela, os botões e o registro de mensagens |
| `LauncherConfig.cs` | Lê o ini e gera os arquivos de configuração |
| `ServerProcess.cs` | Inicia/para Apache e MySQL com segurança |
| `App.config` | Declara o .NET Framework 4.8 |
| `compilar.bat` | Compila sem Visual Studio |
| `gerar-icone.py` | Gera o ícone de gabinete (`.ico` + prévia `.png`) |

## Ícone (opcional, antes de compilar)

Para o executável sair com o ícone de gabinete, gere o ícone uma vez
nesta pasta (precisa de Python com a biblioteca Pillow):

```
pip install Pillow
python gerar-icone.py
```

Isso cria `usbwebserver.ico` e `usbwebserver-icon.png` aqui. Depois é
só compilar normalmente, por qualquer uma das opções abaixo. Se pular
este passo, compila igual, só sem o ícone personalizado.

## Como compilar — opção 1: Visual Studio

1. Abra o arquivo `USBWebServer.csproj` no Visual Studio (2019 ou mais novo).
2. No topo, troque a configuração de **Debug** para **Release**.
3. Menu **Compilar → Compilar Solução** (ou `Ctrl+Shift+B`).
4. O executável gerado fica em `bin\Release\USBWebServer.exe`.

## Como compilar — opção 2: sem Visual Studio

1. Dê dois cliques em `compilar.bat`.
2. Ele usa o `csc.exe` que já vem com o .NET Framework 4.8 do Windows e gera
   o `USBWebServer.exe` nesta mesma pasta.

## Onde colocar o executável

O `USBWebServer.exe` gerado vai na **raiz da pasta do USBWebServer**, ao lado
das pastas `apache2`, `mysql`, `php`, `phpmyadmin`, `root` e `settings`.

Antes de copiar, renomeie o executável antigo para não perder ele, por
exemplo `usbwebserver-original.exe`. Assim, se algo der errado, é só voltar.

## Como testar

1. Copie o novo `USBWebServer.exe` para a raiz, como explicado acima.
2. Abra ele. A janela abre na página **Geral**, no estilo do original,
   mostrando as portas lidas do ini e os dois servidores como parados
   (na barra lateral, Apache e Mysql ganham o selo ✓ verde ao rodar).
3. Clique em **Iniciar tudo**. Apache e MySQL devem ficar "Rodando" em
   poucos segundos. As mensagens deles aparecem no registro da janela.
4. Clique em **Abrir localhost**: deve abrir a página da pasta `root`.
5. Clique em **PHPMyAdmin** e entre com `root` / `usbw`. Teste também
   **Root dir** (abre a pasta `root`), as páginas **Apache**/**Mysql**
   da barra lateral e a página **Configurações** (trocar uma porta,
   salvar e conferir o `settings/usbwebserver.ini`).
6. Minimize a janela: ela deve sumir para a bandeja do sistema (perto
   do relógio) e o site continuar respondendo. Clique duas vezes no
   ícone da bandeja para reabrir.
7. Clique em **Parar tudo** (ou feche a janela no X) e confira que os
   dois voltam para "Parado" e o site para de responder.

Se algo falhar:

- **"A porta já está em uso"**: outro programa está usando a porta do ini
  (um Apache/MySQL já aberto, por exemplo). Feche ele ou troque a porta no
  `settings/usbwebserver.ini`.
- **Servidor para logo depois de iniciar**: veja o registro na janela.
  Erros do Apache também ficam em `apache2/logs/error.log` e os do MySQL
  nos arquivos `.err` dentro de `mysql/data`.
- **Erro de DLL faltando**: instale o Microsoft Visual C++ Redistributable
  (x64) mais recente.

Detalhe: na primeira vez que gera cada arquivo de configuração, o lançador
guarda uma cópia do arquivo anterior com `.bak` no nome (por exemplo
`httpd.conf.bak`), para o caso de alguma edição manual se perder.

## O que ficou para uma próxima versão

- Idiomas usando os arquivos `lang/*.ini` (hoje a interface é só em pt-BR).
- Iniciar automaticamente ao abrir (opções `slocal`/`hide`/`local` do ini).
