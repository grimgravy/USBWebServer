@echo off
rem Compila o lancador do USBWebServer sem precisar do Visual Studio,
rem usando o csc.exe que ja vem com o .NET Framework 4.8 do Windows.
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

if not exist "%CSC%" (
  echo Nao achei o csc.exe do .NET Framework.
  echo Instale o .NET Framework 4.8 ou compile pelo Visual Studio.
  pause
  exit /b 1
)

set ICONE=
if exist usbwebserver.ico set ICONE=/win32icon:usbwebserver.ico

set IMAGEM=
if exist servidor.png set IMAGEM=/resource:servidor.png,USBWebServer.servidor.png
if exist apache.png set IMAGEM=%IMAGEM% /resource:apache.png,USBWebServer.apache.png
if exist mysql.png set IMAGEM=%IMAGEM% /resource:mysql.png,USBWebServer.mysql.png

"%CSC%" /nologo /target:winexe /out:..\USBWebServer.exe %ICONE% %IMAGEM% ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  Program.cs MainForm.cs LauncherConfig.cs Language.cs ServerProcess.cs

if errorlevel 1 (
  echo.
  echo A compilacao falhou. Veja o erro acima.
  pause
  exit /b 1
)

echo.
echo Pronto: USBWebServer.exe gerado na raiz da pasta do USBWebServer
echo (um nivel acima desta pasta launcher, ao lado das
echo pastas apache2, mysql e php). Nao precisa copiar nada.
pause
