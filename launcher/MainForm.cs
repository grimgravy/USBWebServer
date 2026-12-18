using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace USBWebServer
{
    internal sealed class MainForm : Form
    {
        private readonly LauncherConfig _config;
        private readonly ServerProcess _apache;
        private readonly ServerProcess _mysql;
        private readonly Timer _statusTimer;

        private Label _apacheStatus;
        private Label _mysqlStatus;
        private Button _apacheStart;
        private Button _apacheStop;
        private Button _mysqlStart;
        private Button _mysqlStop;
        private Button _startAll;
        private Button _stopAll;
        private TextBox _logBox;

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayStartAll;
        private ToolStripMenuItem _trayStopAll;

        private bool _busy;
        private bool _closeAfterStop;
        private bool _trayBalloonShown;

        public MainForm()
        {
            _config = LauncherConfig.Load();

            _apache = new ServerProcess(
                "Apache",
                _config.ApacheExe,
                "-d \"" + Path.Combine(_config.BaseDir, "apache2") + "\"" +
                " -f \"" + _config.HttpdConf + "\"",
                Path.Combine(_config.BaseDir, "apache2", "bin"),
                Log);

            // O settings/my.ini não traz basedir/datadir/porta, então
            // passamos tudo por linha de comando. O --defaults-file
            // precisa ser o primeiro argumento.
            _mysql = new ServerProcess(
                "MySQL",
                _config.MysqlExe,
                "--defaults-file=\"" + _config.MysqlIni + "\"" +
                " --basedir=\"" + Path.Combine(_config.BaseDir, "mysql") + "\"" +
                " --datadir=\"" + Path.Combine(_config.BaseDir, "mysql", "data") + "\"" +
                " --port=" + _config.MysqlPort.ToString(CultureInfo.InvariantCulture) +
                " --console",
                Path.Combine(_config.BaseDir, "mysql", "bin"),
                Log);

            BuildInterface();
            BuildTrayIcon();

            _statusTimer = new Timer { Interval = 1000 };
            _statusTimer.Tick += delegate { RefreshStatus(); };
            _statusTimer.Start();
            RefreshStatus();

            Log("USBWebServer pronto. Pasta: " + _config.BaseDir);
            Log("Portas lidas de settings\\usbwebserver.ini: Apache " +
                _config.ApachePort + ", MySQL " + _config.MysqlPort + ".");
        }

        // ---------------- Interface ----------------

        // Paleta do visual (v2)
        private static readonly Color HeaderDark = Color.FromArgb(13, 42, 84);
        private static readonly Color HeaderLight = Color.FromArgb(21, 101, 192);
        private static readonly Color Accent = Color.FromArgb(21, 101, 192);
        private static readonly Color Success = Color.FromArgb(46, 125, 50);
        private static readonly Color Danger = Color.FromArgb(198, 40, 40);
        private static readonly Color PageBack = Color.FromArgb(238, 242, 247);
        private static readonly Color CardBorder = Color.FromArgb(205, 214, 226);
        private static readonly Color MutedText = Color.FromArgb(96, 110, 128);

        private void BuildInterface()
        {
            Text = "USBWebServer";
            ClientSize = new Size(640, 560);
            MinimumSize = new Size(656, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.75f);
            BackColor = PageBack;
            Icon = CreateAppIcon();

            // ----- Cabeçalho -----
            Panel header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(640, 96),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint =
                    System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    header.ClientRectangle, HeaderDark, HeaderLight, 0f))
                {
                    g.FillRectangle(brush, header.ClientRectangle);
                }
                using (SolidBrush accent = new SolidBrush(Color.FromArgb(0, 191, 165)))
                {
                    g.FillRectangle(accent, 0, header.Height - 4, header.Width, 4);
                }
                // Título e slogan desenhados direto no cabeçalho, para o
                // degradê aparecer atrás do texto (rótulo transparente no
                // WinForms mostraria um retângulo sólido).
                using (Font titleFont = new Font("Segoe UI", 22f, FontStyle.Bold))
                using (SolidBrush white = new SolidBrush(Color.White))
                {
                    g.DrawString("USBWebServer", titleFont, white, 24, 12);
                }
                using (Font sloganFont = new Font("Segoe UI", 11f, FontStyle.Italic))
                using (SolidBrush light = new SolidBrush(Color.FromArgb(187, 222, 251)))
                {
                    g.DrawString("Seu servidor web portátil, pronto em segundos",
                        sloganFont, light, 27, 56);
                }
                using (Font compFont = new Font("Segoe UI", 9f))
                using (SolidBrush comp = new SolidBrush(Color.FromArgb(144, 202, 249)))
                {
                    string text = "Apache  •  PHP  •  MySQL  •  phpMyAdmin";
                    SizeF size = g.MeasureString(text, compFont);
                    g.DrawString(text, compFont, comp,
                        header.Width - size.Width - 24, 62);
                }
            };
            header.Resize += delegate { header.Invalidate(); };
            Controls.Add(header);

            // ----- Cartões dos servidores -----
            _apacheStatus = AddServerRow("Apache", _config.ApachePort, 116,
                out _apacheStart, out _apacheStop);
            _apacheStart.Click += async delegate { await StartServerAsync(_apache, _config.ApachePort); };
            _apacheStop.Click += async delegate { await StopServerAsync(_apache); };

            _mysqlStatus = AddServerRow("MySQL", _config.MysqlPort, 196,
                out _mysqlStart, out _mysqlStop);
            _mysqlStart.Click += async delegate { await StartServerAsync(_mysql, _config.MysqlPort); };
            _mysqlStop.Click += async delegate { await StopServerAsync(_mysql); };

            // ----- Ações gerais -----
            int y = 284;
            _startAll = MakeButton("▶  Iniciar tudo", 16, y, 146, Success, Color.White);
            _startAll.Click += async delegate { await StartAllAsync(); };
            Controls.Add(_startAll);

            _stopAll = MakeButton("■  Parar tudo", 170, y, 146, Color.White, Danger);
            _stopAll.FlatAppearance.BorderColor = Danger;
            _stopAll.Click += async delegate { await StopAllAsync(); };
            Controls.Add(_stopAll);

            Button openSite = MakeButton("Abrir localhost", 324, y, 146, Accent, Color.White);
            openSite.Click += delegate { OpenBrowser(LocalUrl("/")); };
            Controls.Add(openSite);

            Button openPhpMyAdmin = MakeButton("Abrir phpMyAdmin", 478, y, 146, Accent, Color.White);
            openPhpMyAdmin.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openPhpMyAdmin.Click += delegate { OpenBrowser(LocalUrl("/phpmyadmin/")); };
            Controls.Add(openPhpMyAdmin);

            Label loginInfo = new Label
            {
                Text = "Login do MySQL / phpMyAdmin:  usuário root  •  senha usbw",
                AutoSize = true,
                Location = new Point(16, 336),
                ForeColor = MutedText
            };
            Controls.Add(loginInfo);

            _logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(16, 364),
                Size = new Size(608, 180),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                         AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Consolas", 8.5f),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(38, 50, 66),
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_logBox);
        }

        private Label AddServerRow(string name, int port, int y,
            out Button startButton, out Button stopButton)
        {
            Panel card = new Panel
            {
                Location = new Point(16, y),
                Size = new Size(608, 68),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(card);

            Label nameLabel = new Label
            {
                Text = name,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(27, 45, 69),
                AutoSize = true,
                Location = new Point(18, 10)
            };
            card.Controls.Add(nameLabel);

            Label portLabel = new Label
            {
                Text = "porta " + port,
                Font = new Font("Segoe UI", 9f),
                ForeColor = MutedText,
                AutoSize = true,
                Location = new Point(19, 40)
            };
            card.Controls.Add(portLabel);

            Label status = new Label
            {
                Text = "●  Parado",
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(112, 28),
                Location = new Point(150, 20),
                BackColor = Color.FromArgb(255, 235, 238),
                ForeColor = Danger
            };
            card.Controls.Add(status);

            startButton = MakeButton("▶  Iniciar", 356, 16, 112, Success, Color.White);
            startButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(startButton);

            stopButton = MakeButton("■  Parar", 478, 16, 112, Color.White, Danger);
            stopButton.FlatAppearance.BorderColor = Danger;
            stopButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(stopButton);

            return status;
        }

        private static Button MakeButton(string text, int x, int y, int width,
            Color backColor, Color foreColor)
        {
            Button button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 38),
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = backColor == Color.White ? 1 : 0;
            button.FlatAppearance.BorderColor = CardBorder;
            button.FlatAppearance.MouseOverBackColor =
                ControlPaint.Light(backColor, 0.15f);
            button.FlatAppearance.MouseDownBackColor =
                ControlPaint.Dark(backColor, 0.05f);
            return button;
        }

        // Ícone do gabinete de computador (usbwebserver.ico), embutido no
        // executável pelo ApplicationIcon do projeto / /win32icon do
        // compilar.bat. A janela usa o mesmo ícone do arquivo .exe.
        private static Icon CreateAppIcon()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                    return icon;
            }
            catch
            {
                // Se algo der errado, usa o ícone padrão do Windows.
            }
            return SystemIcons.Application;
        }

        // ---------------- Bandeja do sistema ----------------

        // Ícone perto do relógio. Minimizar manda a janela para cá
        // (segundo plano, servidores continuando rodando); o botão X
        // continua encerrando o programa, parando os servidores.
        private void BuildTrayIcon()
        {
            _trayMenu = new ContextMenuStrip();

            ToolStripMenuItem openItem = new ToolStripMenuItem("Abrir");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { RestoreFromTray(); };
            _trayMenu.Items.Add(openItem);

            _trayStartAll = new ToolStripMenuItem("Iniciar tudo");
            _trayStartAll.Click += async delegate { await StartAllAsync(); };
            _trayMenu.Items.Add(_trayStartAll);

            _trayStopAll = new ToolStripMenuItem("Parar tudo");
            _trayStopAll.Click += async delegate { await StopAllAsync(); };
            _trayMenu.Items.Add(_trayStopAll);

            _trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Sair");
            // Close() passa pelo OnFormClosing, que para os servidores
            // antes de encerrar, igual ao botão X.
            exitItem.Click += delegate { Close(); };
            _trayMenu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "USBWebServer",
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (WindowState == FormWindowState.Minimized)
            {
                // Some da barra de tarefas e fica só na bandeja.
                ShowInTaskbar = false;
                Hide();

                if (!_trayBalloonShown && _trayIcon != null)
                {
                    _trayBalloonShown = true;
                    _trayIcon.BalloonTipTitle = "USBWebServer";
                    _trayIcon.BalloonTipText =
                        "O USBWebServer continua rodando em segundo plano, " +
                        "na bandeja do sistema. Clique duas vezes no ícone " +
                        "para reabrir a janela.";
                    _trayIcon.BalloonTipIcon = ToolTipIcon.Info;
                    _trayIcon.ShowBalloonTip(4000);
                }
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // Esconde e descarta o ícone para não deixar ícone fantasma
            // na bandeja depois de sair.
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_statusTimer != null)
            {
                _statusTimer.Stop();
                _statusTimer.Dispose();
            }
            base.OnFormClosed(e);
        }

        private string LocalUrl(string path)
        {
            if (_config.ApachePort == 80)
                return "http://localhost" + path;
            return "http://localhost:" + _config.ApachePort + path;
        }

        private void OpenBrowser(string url)
        {
            if (!_apache.IsRunning)
            {
                MessageBox.Show(
                    "O Apache ainda não está rodando. Clique em Iniciar primeiro.",
                    "USBWebServer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Process.Start(url);
            }
            catch (Exception ex)
            {
                ShowError("Não consegui abrir o navegador.\n" + ex.Message);
            }
        }

        // ---------------- Iniciar / parar ----------------

        private async Task StartServerAsync(ServerProcess server, int port)
        {
            if (_busy || server.IsRunning)
                return;

            if (IsPortInUse(port))
            {
                ShowError(
                    "A porta " + port + " já está em uso por outro programa.\n\n" +
                    "Feche o programa que está usando essa porta ou troque a porta " +
                    "em settings\\usbwebserver.ini e abra o lançador de novo.");
                return;
            }

            _busy = true;
            RefreshStatus();
            try
            {
                _config.GenerateConfigFiles();
                server.Start();

                // Espera um instante para perceber falha imediata
                // (porta ocupada, DLL faltando, erro de configuração).
                await Task.Delay(900);
                if (!server.IsRunning)
                {
                    ShowError(
                        "O servidor parou logo depois de iniciar.\n\n" +
                        "Veja as mensagens no registro abaixo. " +
                        "Erros do Apache também ficam em apache2\\logs\\error.log " +
                        "e os do MySQL nos arquivos .err dentro de mysql\\data.");
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                _busy = false;
                RefreshStatus();
            }
        }

        private async Task StopServerAsync(ServerProcess server)
        {
            if (_busy || !server.IsRunning)
                return;

            _busy = true;
            RefreshStatus();
            try
            {
                await Task.Run(delegate { StopOne(server); });
            }
            finally
            {
                _busy = false;
                RefreshStatus();
            }
        }

        private async Task StartAllAsync()
        {
            await StartServerAsync(_mysql, _config.MysqlPort);
            await StartServerAsync(_apache, _config.ApachePort);
        }

        private async Task StopAllAsync()
        {
            if (_busy)
                return;

            _busy = true;
            RefreshStatus();
            try
            {
                await Task.Run(delegate
                {
                    StopOne(_apache);
                    StopOne(_mysql);
                });
            }
            finally
            {
                _busy = false;
                RefreshStatus();
            }
        }

        private void StopOne(ServerProcess server)
        {
            if (!server.IsRunning)
                return;

            if (server == _apache)
            {
                server.Stop(delegate
                {
                    // Pede o desligamento limpo ao Apache e espera o
                    // processo principal encerrar.
                    ProcessStartInfo info = new ProcessStartInfo
                    {
                        FileName = _config.ApacheExe,
                        Arguments = "-k shutdown" +
                            " -d \"" + Path.Combine(_config.BaseDir, "apache2") + "\"" +
                            " -f \"" + _config.HttpdConf + "\"",
                        WorkingDirectory = Path.Combine(_config.BaseDir, "apache2", "bin"),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (Process shutdown = Process.Start(info))
                    {
                        if (shutdown != null)
                            shutdown.WaitForExit(5000);
                    }
                    return server.WaitForExit(5000);
                });
            }
            else
            {
                // Ctrl+C é o sinal de desligamento limpo do mysqld.
                server.Stop(delegate { return server.TrySendCtrlC(10000); });
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_closeAfterStop && (_apache.IsRunning || _mysql.IsRunning))
            {
                // Não fecha com servidor rodando: para tudo antes.
                e.Cancel = true;
                StopAndCloseAsync();
                return;
            }
            base.OnFormClosing(e);
        }

        private async void StopAndCloseAsync()
        {
            // Se já houver uma parada em andamento, espera ela terminar.
            while (_busy)
                await Task.Delay(200);

            await StopAllAsync();
            _closeAfterStop = true;
            Close();
        }

        // ---------------- Utilidades ----------------

        private static bool IsPortInUse(int port)
        {
            try
            {
                foreach (System.Net.IPEndPoint endpoint in
                    IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                {
                    if (endpoint.Port == port)
                        return true;
                }
            }
            catch
            {
                // Se não der para consultar, deixa o servidor tentar e
                // o erro aparece no registro.
            }
            return false;
        }

        private void RefreshStatus()
        {
            UpdateStatusLabel(_apacheStatus, _apache.IsRunning);
            UpdateStatusLabel(_mysqlStatus, _mysql.IsRunning);

            _apacheStart.Enabled = !_busy && !_apache.IsRunning;
            _apacheStop.Enabled = !_busy && _apache.IsRunning;
            _mysqlStart.Enabled = !_busy && !_mysql.IsRunning;
            _mysqlStop.Enabled = !_busy && _mysql.IsRunning;
            _startAll.Enabled = !_busy && (!_apache.IsRunning || !_mysql.IsRunning);
            _stopAll.Enabled = !_busy && (_apache.IsRunning || _mysql.IsRunning);

            if (_trayIcon != null)
            {
                // Tooltip curto (limite de 63 caracteres do NotifyIcon).
                _trayIcon.Text = "USBWebServer - Apache: " +
                    (_apache.IsRunning ? "rodando" : "parado") +
                    ", MySQL: " +
                    (_mysql.IsRunning ? "rodando" : "parado");
                _trayStartAll.Enabled = _startAll.Enabled;
                _trayStopAll.Enabled = _stopAll.Enabled;
            }
        }

        private static void UpdateStatusLabel(Label label, bool running)
        {
            label.Text = running ? "●  Rodando" : "●  Parado";
            label.ForeColor = running ? Success : Danger;
            label.BackColor = running
                ? Color.FromArgb(232, 245, 233)
                : Color.FromArgb(255, 235, 238);
        }

        private void Log(string message)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(Log), message);
                return;
            }

            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message;
            _logBox.AppendText(line + Environment.NewLine);

            // Mantém o registro leve em sessões longas.
            if (_logBox.TextLength > 60000)
                _logBox.Text = _logBox.Text.Substring(_logBox.TextLength - 40000);
        }

        private void ShowError(string message)
        {
            Log("Erro: " + message.Replace("\n", " "));
            // Se estava minimizado na bandeja (ex.: iniciar pelo menu
            // do ícone), reabre a janela para mostrar o erro e o registro.
            if (!Visible)
                RestoreFromTray();
            MessageBox.Show(message, "USBWebServer",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
