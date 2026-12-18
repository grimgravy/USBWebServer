using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace USBWebServer
{
    /// <summary>
    /// Controla um processo servidor (Apache ou MySQL): inicia oculto,
    /// captura a saída para o log e encerra da forma mais limpa possível.
    /// </summary>
    internal sealed class ServerProcess
    {
        private readonly string _displayName;
        private readonly string _exePath;
        private readonly string _arguments;
        private readonly string _workingDirectory;
        private readonly Action<string> _log;
        private Process _process;

        public ServerProcess(string displayName, string exePath, string arguments,
            string workingDirectory, Action<string> log)
        {
            _displayName = displayName;
            _exePath = exePath;
            _arguments = arguments;
            _workingDirectory = workingDirectory;
            _log = log;
        }

        public string Name
        {
            get { return _displayName; }
        }

        public bool IsRunning
        {
            get
            {
                try
                {
                    return _process != null && !_process.HasExited;
                }
                catch
                {
                    return false;
                }
            }
        }

        public void Start()
        {
            if (IsRunning)
                return;

            if (!File.Exists(_exePath))
            {
                throw new FileNotFoundException(
                    "Executável do " + _displayName + " não encontrado:\n" + _exePath +
                    "\n\nConfira se este lançador está na pasta raiz do USBWebServer, " +
                    "ao lado das pastas apache2, mysql e php.",
                    _exePath);
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = _exePath,
                Arguments = _arguments,
                WorkingDirectory = _workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            _process.OutputDataReceived += OnOutputReceived;
            _process.ErrorDataReceived += OnOutputReceived;

            try
            {
                _process.Start();
            }
            catch (Win32Exception ex)
            {
                _process.Dispose();
                _process = null;
                throw new InvalidOperationException(
                    "Não consegui iniciar o " + _displayName + ".\n" + ex.Message +
                    "\n\nSe a mensagem falar de DLL faltando, instale o " +
                    "Microsoft Visual C++ Redistributable (x64) mais recente.",
                    ex);
            }

            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
            _log(_displayName + " iniciado (PID " + _process.Id + ").");
        }

        /// <summary>
        /// Tenta encerrar de forma limpa e, se não der, mata os processos
        /// deste executável. Pode levar alguns segundos: chame fora da
        /// thread da interface.
        /// </summary>
        public void Stop(Func<bool> tryGracefulShutdown)
        {
            if (!IsRunning)
            {
                _process = null;
                return;
            }

            bool exited = false;
            if (tryGracefulShutdown != null)
            {
                try { exited = tryGracefulShutdown(); }
                catch { exited = false; }
            }

            if (!exited && IsRunning)
            {
                _log(_displayName + ": encerrando o processo diretamente.");
                KillMatchingProcesses();
            }

            try
            {
                if (_process != null)
                    _process.WaitForExit(3000);
            }
            catch { /* processo já encerrado */ }

            if (_process != null)
            {
                _process.Dispose();
                _process = null;
            }

            _log(_displayName + " parado.");
        }

        public bool WaitForExit(int milliseconds)
        {
            try
            {
                return _process == null || _process.WaitForExit(milliseconds);
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Mata todos os processos com o mesmo nome de executável que
        /// estejam rodando a partir desta pasta (o Apache cria um
        /// processo filho; matar só o pai deixaria a porta ocupada).
        /// </summary>
        private void KillMatchingProcesses()
        {
            string processName = Path.GetFileNameWithoutExtension(_exePath);
            foreach (Process candidate in Process.GetProcessesByName(processName))
            {
                try
                {
                    string candidatePath = null;
                    try { candidatePath = candidate.MainModule.FileName; }
                    catch { /* sem permissão para ler o caminho */ }

                    // Só mata o que é desta pasta (ou o processo que nós
                    // mesmos iniciamos), para não derrubar outra cópia do
                    // USBWebServer rodando em outro lugar.
                    bool isOurs =
                        (_process != null && candidate.Id == _process.Id) ||
                        (candidatePath != null &&
                         string.Equals(candidatePath, _exePath, StringComparison.OrdinalIgnoreCase));

                    if (isOurs)
                    {
                        candidate.Kill();
                        candidate.WaitForExit(3000);
                    }
                }
                catch
                {
                    // Processo já terminou ou sem permissão: segue em frente.
                }
                finally
                {
                    candidate.Dispose();
                }
            }
        }

        private void OnOutputReceived(object sender, DataReceivedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                _log("[" + _displayName + "] " + e.Data.Trim());
        }

        // ---- Encerramento limpo do MySQL via Ctrl+C no console dele ----

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeConsole();

        [DllImport("kernel32.dll")]
        private static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);

        private const uint CtrlCEvent = 0;

        /// <summary>
        /// Envia um Ctrl+C para o console do processo, que é o sinal que
        /// o mysqld usa para desligar gravando tudo com segurança.
        /// Retorna true se o processo encerrou dentro do prazo.
        /// </summary>
        public bool TrySendCtrlC(int waitMilliseconds)
        {
            if (!IsRunning)
                return true;

            int pid = _process.Id;

            // Solta o console atual (se houver) para poder anexar no do MySQL.
            FreeConsole();
            if (!AttachConsole(pid))
                return false;

            try
            {
                // Ignora o Ctrl+C neste lançador, para ele não fechar junto.
                SetConsoleCtrlHandler(IntPtr.Zero, true);
                GenerateConsoleCtrlEvent(CtrlCEvent, 0);
                Thread.Sleep(200);
                SetConsoleCtrlHandler(IntPtr.Zero, false);
            }
            finally
            {
                FreeConsole();
            }

            return WaitForExit(waitMilliseconds);
        }
    }
}
