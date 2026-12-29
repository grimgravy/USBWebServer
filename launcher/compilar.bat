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

rem Carimba a versao do programa (tag mais nova do Git, ou a
rem versao reserva 1.0.0 sem Git/tags), igual a compilacao pelo
rem Visual Studio. Se o PowerShell falhar, gera o arquivo com a
rem versao reserva para a compilacao nao quebrar.
if not exist obj mkdir obj
powershell -NoProfile -ExecutionPolicy Bypass -File StampVersion.ps1 -FallbackVersion 1.0.0 -ProjectDir "%CD%" -OutputFile "%CD%\obj\USBWebServerVersionInfo.cs"
if exist obj\USBWebServerVersionInfo.cs goto versao_ok
echo using System.Reflection;> obj\USBWebServerVersionInfo.cs
echo [assembly: AssemblyVersion("1.0.0.0")]>> obj\USBWebServerVersionInfo.cs
echo [assembly: AssemblyFileVersion("1.0.0.0")]>> obj\USBWebServerVersionInfo.cs
echo [assembly: AssemblyInformationalVersion("1.0.0")]>> obj\USBWebServerVersionInfo.cs
:versao_ok

"%CSC%" /nologo /target:winexe /out:..\USBWebServer.exe %ICONE% %IMAGEM% ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  Program.cs MainForm.cs LauncherConfig.cs Language.cs ServerProcess.cs UpdateChecker.cs obj\USBWebServerVersionInfo.cs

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
