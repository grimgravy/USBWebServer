using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace USBWebServer
{
    internal sealed class MainForm : Form
    {
        private readonly LauncherConfig _config;
        private ServerProcess _apache;
        private ServerProcess _mysql;
        private readonly Timer _statusTimer;

        // Página Geral
        private Label _geralStatus;
        private Button _startAll;
        private Button _stopAll;

        // Páginas Apache / Mysql
        private Label _apacheStatus;
        private Label _mysqlStatus;
        private Label _apachePortLabel;
        private Label _mysqlPortLabel;
        private Button _apacheStart;
        private Button _apacheStop;
        private Button _apacheRestart;
        private Button _mysqlStart;
        private Button _mysqlStop;
        private Button _mysqlRestart;

        // Barra lateral
        private readonly List<Button> _menuButtons = new List<Button>();
        private Label _menuApacheMark;
        private Label _menuMysqlMark;

        // Páginas e registro
        private readonly List<Panel> _pages = new List<Panel>();
        private Panel _logPanel;
        private TextBox _logBox;

        // Página Configurações
        private NumericUpDown _apachePortInput;
        private NumericUpDown _mysqlPortInput;
        private TextBox _rootDirInput;
        private CheckBox _openBrowserCheck;
        private CheckBox _hideOnStartCheck;

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayStartAll;
        private ToolStripMenuItem _trayStopAll;
        private ToolStripMenuItem _trayRestartAll;
        private ToolStripMenuItem _trayApacheStart;
        private ToolStripMenuItem _trayApacheStop;
        private ToolStripMenuItem _trayApacheRestart;
        private ToolStripMenuItem _trayMysqlStart;
        private ToolStripMenuItem _trayMysqlStop;
        private ToolStripMenuItem _trayMysqlRestart;

        private bool _busy;
        private bool _closeAfterStop;
        private bool _trayBalloonShown;

        // "Ocultar USBWebserver ao iniciar": a primeira tentativa de
        // mostrar a janela é segurada (ver SetVisibleCore), para o
        // programa nascer só no ícone da bandeja, sem piscar na tela.
        private bool _startHiddenPending;

        public MainForm()
        {
            _config = LauncherConfig.Load();
            _startHiddenPending = _config.HideOnStart;
            if (_startHiddenPending)
                ShowInTaskbar = false;
            CreateServerProcesses();

            BuildInterface();
            BuildTrayIcon();
            ShowPage(0);

            _statusTimer = new Timer { Interval = 1000 };
            _statusTimer.Tick += delegate { RefreshStatus(); };
            _statusTimer.Start();
            RefreshStatus();

            Log("USBWebServer pronto. Pasta: " + _config.BaseDir);
            Log("Portas lidas de settings\\usbwebserver.ini: Apache " +
                _config.ApachePort + ", MySQL " + _config.MysqlPort + ".");
        }

        // Cria (ou recria, depois de salvar configurações) os objetos que
        // controlam os processos, com as portas atuais do ini.
        private void CreateServerProcesses()
        {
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
        }

        // ---------------- Interface (estilo do USBWebserver original) ----------------

        // Paleta inspirada na janela do USBWebserver original:
        // moldura azul-marinho, área central branca, botões azul-marinho
        // à esquerda e barra lateral azul à direita.
        private static readonly Color NavyDark = Color.FromArgb(10, 38, 74);
        private static readonly Color Navy = Color.FromArgb(13, 52, 96);
        private static readonly Color NavyButton = Color.FromArgb(16, 58, 104);
        private static readonly Color SidebarBlue = Color.FromArgb(31, 82, 128);
        private static readonly Color SidebarSelected = Color.FromArgb(220, 232, 244);
        private static readonly Color Success = Color.FromArgb(46, 160, 67);
        private static readonly Color Danger = Color.FromArgb(198, 40, 40);
        private static readonly Color MutedText = Color.FromArgb(96, 110, 128);
        private static readonly Color DarkText = Color.FromArgb(27, 45, 69);

        private void BuildInterface()
        {
            Text = "USBWebServer";
            ClientSize = new Size(720, 440);
            MinimumSize = new Size(720, 460);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.75f);
            BackColor = NavyDark;
            Icon = CreateAppIcon();

            BuildHeader();
            BuildSidebar();
            BuildContent();
            BuildFooter();
        }

        private void BuildHeader()
        {
            Panel header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(720, 54),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint =
                    System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    header.ClientRectangle, NavyDark, Navy, 0f))
                {
                    g.FillRectangle(brush, header.ClientRectangle);
                }

                // Ícone pequeno ao lado do título, como no original.
                try
                {
                    using (Bitmap iconBitmap = Icon.ToBitmap())
                    {
                        g.DrawImage(iconBitmap, new Rectangle(14, 11, 32, 32));
                    }
                }
                catch
                {
                    // Sem ícone desenhado, o título continua aparecendo.
                }

                using (Font titleFont = new Font("Segoe UI", 16f, FontStyle.Bold))
                using (SolidBrush white = new SolidBrush(Color.White))
                {
                    g.DrawString("USBWebserver", titleFont, white, 54, 10);
                }

                using (Font compFont = new Font("Segoe UI", 9f))
                using (SolidBrush light = new SolidBrush(Color.FromArgb(160, 195, 230)))
                {
                    string text = "Apache  •  PHP  •  MySQL  •  phpMyAdmin";
                    SizeF size = g.MeasureString(text, compFont);
                    g.DrawString(text, compFont, light,
                        header.Width - size.Width - 16, 19);
                }
            };
            header.Resize += delegate { header.Invalidate(); };
            Controls.Add(header);
        }

        private void BuildSidebar()
        {
            Panel sidebar = new Panel
            {
                Location = new Point(520, 54),
                Size = new Size(190, 352),
                BackColor = SidebarBlue,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right
            };
            Controls.Add(sidebar);

            string[] items = { "Geral", "Apache", "Mysql", "Configurações", "Sobre" };
            for (int i = 0; i < items.Length; i++)
            {
                int pageIndex = i;
                Button item = new Button
                {
                    Text = items[i],
                    Location = new Point(0, i * 56),
                    Size = new Size(190, 56),
                    Font = new Font("Segoe UI", 11f),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(18, 0, 0, 0),
                    FlatStyle = FlatStyle.Flat,
                    UseVisualStyleBackColor = false,
                    Cursor = Cursors.Hand,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                item.FlatAppearance.BorderSize = 0;
                item.Click += delegate { ShowPage(pageIndex); };
                sidebar.Controls.Add(item);
                _menuButtons.Add(item);

                // Selo de status (✓ verde / ● cinza) dos servidores.
                if (i == 1 || i == 2)
                {
                    Label mark = new Label
                    {
                        Text = "●",
                        Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                        TextAlign = ContentAlignment.MiddleCenter,
                        Size = new Size(34, 56),
                        Location = new Point(150, i * 56),
                        BackColor = Color.Transparent,
                        Anchor = AnchorStyles.Top | AnchorStyles.Right
                    };
                    sidebar.Controls.Add(mark);
                    mark.BringToFront();
                    // Clicar no selo também abre a página do servidor.
                    mark.Click += delegate { ShowPage(pageIndex); };
                    if (i == 1)
                        _menuApacheMark = mark;
                    else
                        _menuMysqlMark = mark;
                }
            }
        }

        private void BuildContent()
        {
            Panel content = new Panel
            {
                Location = new Point(10, 54),
                Size = new Size(500, 352),
                BackColor = Color.White,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                         AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(content);

            Panel geral = BuildGeralPage();
            Panel apache = BuildServerPage("Apache", true);
            Panel mysql = BuildServerPage("Mysql", false);
            Panel config = BuildConfigPage();
            Panel about = BuildAboutPage();

            Panel[] pages = { geral, apache, mysql, config, about };
            foreach (Panel page in pages)
            {
                page.Dock = DockStyle.Fill;
                page.BackColor = Color.White;
                content.Controls.Add(page);
                _pages.Add(page);
            }

            // Registro de mensagens recolhível, por cima da página atual.
            _logPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 150,
                BackColor = Color.White,
                Visible = false
            };
            _logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 8.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(38, 50, 66),
                BorderStyle = BorderStyle.FixedSingle
            };
            _logPanel.Controls.Add(_logBox);
            content.Controls.Add(_logPanel);
            _logPanel.BringToFront();
        }

        private void BuildFooter()
        {
            Label site = new Label
            {
                Text = "www.UsbWebserver.net",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(150, 175, 205),
                AutoSize = true,
                Location = new Point(180, 414),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            Controls.Add(site);

            Button logToggle = new Button
            {
                Text = "Registro de mensagens",
                Location = new Point(520, 408),
                Size = new Size(190, 26),
                Font = new Font("Segoe UI", 9f),
                BackColor = Navy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            logToggle.FlatAppearance.BorderSize = 0;
            logToggle.Click += delegate
            {
                _logPanel.Visible = !_logPanel.Visible;
                if (_logPanel.Visible)
                    _logPanel.BringToFront();
            };
            Controls.Add(logToggle);
        }

        private void ShowPage(int index)
        {
            for (int i = 0; i < _pages.Count; i++)
                _pages[i].Visible = i == index;

            for (int i = 0; i < _menuButtons.Count; i++)
            {
                bool selected = i == index;
                _menuButtons[i].BackColor = selected ? SidebarSelected : SidebarBlue;
                _menuButtons[i].ForeColor = selected ? DarkText : Color.White;
                _menuButtons[i].FlatAppearance.MouseOverBackColor =
                    selected ? SidebarSelected : Color.FromArgb(43, 99, 150);
                _menuButtons[i].FlatAppearance.MouseDownBackColor =
                    selected ? SidebarSelected : SidebarBlue;
            }

            // Ao abrir Configurações, mostra os valores atuais do ini.
            if (index == 3 && _apachePortInput != null)
            {
                _apachePortInput.Value = _config.ApachePort;
                _mysqlPortInput.Value = _config.MysqlPort;
                _rootDirInput.Text = _config.RootDir;
                _openBrowserCheck.Checked = _config.OpenBrowserOnStart;
                _hideOnStartCheck.Checked = _config.HideOnStart;
            }
        }

        // ---------------- Página Geral (estilo da captura) ----------------

        private Panel BuildGeralPage()
        {
            Panel page = new Panel();

            // Botões azul-marinho empilhados à esquerda, como no original.
            Button rootDir = MakeNavyButton("Root dir", 24, 28);
            rootDir.Click += delegate { OpenRootDir(); };
            page.Controls.Add(rootDir);

            Button localhost = MakeNavyButton("Localhost", 24, 76);
            localhost.Click += delegate { OpenBrowser(LocalUrl("/")); };
            page.Controls.Add(localhost);

            Button phpMyAdmin = MakeNavyButton("PHPMyAdmin", 24, 124);
            phpMyAdmin.Click += delegate { OpenBrowser(LocalUrl("/phpmyadmin/")); };
            page.Controls.Add(phpMyAdmin);

            // No original o quarto botão levava ao site do projeto; aqui
            // ele leva ao repositório do Alan, que é o projeto dele.
            Button github = MakeNavyButton("GitHub do projeto", 24, 172);
            github.Click += delegate
            {
                OpenExternal("https://github.com/grimgravy/USBWebServer");
            };
            page.Controls.Add(github);

            // Imagem do servidor com globo, ao lado dos botões, embutida
            // no executável (servidor.png). Se o recurso não for
            // encontrado, volta para a ilustração desenhada por código.
            Image serverImage = LoadServerImage();
            if (serverImage != null)
            {
                PictureBox picture = new PictureBox
                {
                    Location = new Point(238, 24),
                    Size = new Size(238, 196),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left,
                    BackColor = Color.White,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Image = serverImage
                };
                page.Controls.Add(picture);
                picture.BringToFront();
            }
            else
            {
                Panel illustration = new Panel
                {
                    Location = new Point(238, 24),
                    Size = new Size(238, 196),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left
                };
                illustration.Paint += delegate(object sender, PaintEventArgs e)
                {
                    DrawServerIllustration(e.Graphics, illustration.ClientRectangle);
                };
                illustration.Resize += delegate { illustration.Invalidate(); };
                page.Controls.Add(illustration);
            }

            _geralStatus = new Label
            {
                AutoSize = true,
                Location = new Point(24, 232),
                Font = new Font("Segoe UI", 10f),
                ForeColor = DarkText
            };
            page.Controls.Add(_geralStatus);

            _startAll = MakeButton("▶  Iniciar tudo", 24, 262, 150, Success, Color.White);
            _startAll.Click += async delegate { await StartAllAsync(); };
            page.Controls.Add(_startAll);

            _stopAll = MakeButton("■  Parar tudo", 186, 262, 150, Color.White, Danger);
            _stopAll.FlatAppearance.BorderColor = Danger;
            _stopAll.Click += async delegate { await StopAllAsync(); };
            page.Controls.Add(_stopAll);

            Label loginInfo = new Label
            {
                Text = "Login do MySQL / phpMyAdmin:  usuário root  •  senha usbw",
                AutoSize = true,
                Location = new Point(24, 312),
                ForeColor = MutedText,
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            page.Controls.Add(loginInfo);

            return page;
        }

        // Cópia da imagem do servidor (servidor.png) em base64, para
        // ela aparecer mesmo compilando sem o arquivo PNG na pasta
        // (por exemplo, pelo compilar.bat sem o servidor.png ao lado).
        private const string ServerImageBase64 =
            "iVBORw0KGgoAAAANSUhEUgAAAckAAAHcCAMAAACK+qFrAAADAFBMVEX///////79/////v/+/v/+/v7+/v3+/f79/v79/f79/f39" +
            "/fz9/P77/f77/P38+/z8+/v6+/z7+vz6+vz6+vr6+fr6+vn5+fv5+vn5+fn5+vj5+Pn3+/z4+fv2+fn4+Pr4+Pj4+Pf2+Pr1+Pn3" +
            "9/n49/f39/f39/b19/r19/f39vj39vb29vb29vX09vj09vb29ff19ff19fX19Pf19fT09PXz9fjz9ffy9ffy9Pjz9fbz9fXz9PXy" +
            "9PXy9PP08/Xz8/Xz8/Pz8vTy8vTz8/Ly8/Hy8vLy8vHz8fLw9vnw8/fx8/Tx8/Lw8vPx8fPx8fHv8fPv8fHu8fDw8PLx8PDw8PDv" +
            "8PHu8PLu8PHv8O/w7/Lw7+/v7+/u7/Dv7+7v7vDu7u7u7fDu7u3t8vXt8PDt7/Pt7/Ht7+/s7vDs7u/s7u7t7e/t7e3q7/Lr7e7r" +
            "7ezo8PXf7/nt7O3s7Ozs7Ovr7Ozq7O7q7O3q7Ozq7Ovq7Orr6+zq6+3r6+rr6uzq6uvo6+7o6uzo6+ro6evn6ezn6evp6enj6vDl" +
            "6evo6Onm6Orn5+jl5+nl5+fl5ebk6Ork5ufi5+rh5ejj5ebh5ebj5OTh4+Xg5Obf4+Th4uLf4uPg4ODb6fTb5eze4uTb4ufd4OLa" +
            "4OXc3+Dc3t/c3t3Z3uHa3dzb3N3Z293Z3NvY3N3X29zZ2tzZ2drX2drS6ffT5PHS4OrV29zS2+LV2NvV2NjS2NvI5PXI3e7J2eXC" +
            "2eu64PW52fCu3Pai2vjT1tjR1djP1djP0tXN0tbL09nG1N7J0NXLztHJztLIztLFzdXGzdDGy8/Dys/Dyc3Dxsm70eOw0ey/ydC2" +
            "ytm+x8y+xMm6xcyyxtSk0vCW0fSiyOeVyOyHzveCyPOCxfB4xfS7wse6vsK1wcm0vcOvvceiv9aPwOeGvul+wfB6wvJ9vux+u+l4" +
            "wvN4vO5zwPJxu+6vuL6ts7ems7yStdF4uOl4tOVvtulns+ikrbOgqK2IqsReq+SXnqR8m7OAipJscneIscUIAAD8jklEQVR42uy9" +
            "CUDVZdb4T5qv5rCI0hjTVckcAkNRknxHlCQNhwQRC4wCJXcRESS3oBRXBBdEAVkkBBFUBERQXBoUSjARZJIZwxaICafMhBKFV/69" +
            "/3PO8zzf5d4LUtOo8/48IVwuuMTnnvU55zwGBo/kkTySR/JIHskjeSSP5JE8kkfySB7JI3kkj+SRPDTSrUcP/vHRz+I/GSOI9hMG" +
            "3bt3f/ST+Q8UM3uvkPfee2/ZQjfrPoSy+yOS/1lCtMymbU1Ky8hIS0tPS8tIjV3rbWMEOvoI5X+SUYX3fRw3JKSlpaaksDeQ1LTU" +
            "mHC3/r0MiOYjnP8R0scuNC41NXE3CTBMRZbxu+FBxu6IN57rLb7vURz0UEsvu1W7EhNT4uNTdnNJSUwhkrtTiGrqzkBHU/zOx3o8" +
            "QvkQekZmMHsM8I1OTU/ZHY+yezd7252YmMg+B5ZMR3dHeg1BO9ujR7dHP7uHS3oAx8fNX96QmMrMarwkSDIOScbtlgVpRgeM6kMw" +
            "H/30Hi75/YSwnYmpxIkI7mICHwFmXHxcnCDJAUMIlB671nVgD4T5iObDEKviOxOHcHCOoHucFXDbJUlcbGxsHKBVk4RvTYR4dlfk" +
            "GyN6yH/QI3mQYjIycCfYVJQ4ghgXuxMFIEaj0CegkvAFZIjfADqaSEYYXWdi9KIRJo+C2QcqjxsY9LYOiAWMcYlxcYwkUIvVQxKe" +
            "hM9jASJ9ht+G5jZu1040tIm71kwe8Ijjg6vjPDbIc2siqSM3qQIUJxktZOcuQLlTIbtITeNBe3dhLBSfAi52s8cI40c/1wcQqnbv" +
            "47YhETiCy4sTomAVrSVaT4OCktaKwGgnqvTu6KVjTHs88pn3Vfo5rY5jznE3JwlxTewvI7lLQRL0E8LcxNTEnatdzXs8yk7uk/R2" +
            "WBWblJqym0AKsxqrh+EWFBVQ9TNbGVMSAMvSk5Rda72tqaTX41F+8m/0jQbdBvpHozbGJbJwlZlVILENFE9CtEXI9u3bFR+0n96y" +
            "fUcM/YaYGFlJIbDdvcV/vOnjVI9/xPLfkjn2HrAoJoX4JSaqSIL8IpLiqe07ZHu7k8OMiYZoKDElbvObQ03lxoNH8huq5B88tiam" +
            "paawUqrgiBlGnLCqjOBWmWRkREREZOSWLfRBCGIUJLczptu3q4wwVRTgz98WYI8lvUeK+RsRpOq4yYR1ADCFFWnitHzjTrUqSiC3" +
            "bwFwGzZIDDds2LCeSG6h9+yhUNCt+BoAV0rGNiZ+V0wMpprR/tZGBiIEenSy+a9kHOgeTewCwDmm0NGGTFKOVLcp4hm1aJNcr5+k" +
            "EPgzIqN3cbWMj4+BX7tjNiwYjckJOM1HHP+1UPU5ry2JifEx8fIhh9BGraB0i2Q8mcATG3RlLXzPZnjbwBlvieRY4bOoKFBMZmtj" +
            "sEgUAwHRdvC/kSHO5r1JKR/x+LViOWdLApbhYmKovAZ5H9ZnJIjbtm3bunVr9BYFSRDEGLljx/YoQXLdunXhIKCT4WvXbt68ecPm" +
            "zfBxLQijid8P3wtfWRsVtWNrJItnKa5lXhT0dO0ce9NueEL9qH3kF3pHeGfmHpkARjWODGoiI6lOG4EkIkRdQg3kzhBUbt0GblqZ" +
            "Hq5dK5MErBsQIYJci+ZW9qIbECy+NCSGkkTD370lbGr/xx575C5/oYM0mxwWm5iaKAwqO8rYJbvFrShRjCF7v4VooPHcDLAiFaZ1" +
            "7apV4UwA3urVq9cKIbyyENGoqK1btmsJutBtO2NjE2M3e5ibPKLTZWU0MHFctTMlJY47Rqm0ijmf0MctDKE+kgziOmFZw8K0SUqP" +
            "mYFVk4xUkozABCYiMgpePfQCik2Mi42aP9L0EaiuiPG4sGjI5iAVEB05dFwlW1XuFqMUgj97FsKsE55x9Tq0o+Hh74dxiitXrAiT" +
            "dJLz1IGpCHWR4YYNEfjMlqgtGPuA7NiBByuRC8f0fWRiO6/H9bZdtguPHHfG8T4cPSQlTVSQJD+5QXJ3MskwWbRIwjM6qrle4TiR" +
            "ZATqNiO5ZTt60B07ojHx3Lkz0t/RvPejY5MOynG9LGbtTE3di22NoqEKSFKFW0Fyi6yTioBVjm+A34bw1STrNoQtCw0NXSHJqlWr" +
            "4HP2HnVUAgkOkztORhX+EMAYEbE+fDXoJZBkdQZF3S9659a18237Ysng8Uf6qaqOD/bakpqWSp2pKTzIkRpyGMStW2WKkToiOKLd" +
            "FL4wfEUok+Vr1ixfviYsNPQ9+nQVk5Ugq9CJAuT1PJwFWbd27UYOmL0wkCH5YV7341nP1p07o0Ltn3zEUWgjvqzNXDdgVVXIbh7n" +
            "EENGEjKOaIUydkZytRTVrBYkVyxfHrZ8xYrQd99lJCUtRZJhYaifYWFSSCsHt5LvFBHVBpkkPLNly84t65ZOsOj1CCNVp/uMD4+j" +
            "tn9EKdpSKVZV13LkQ44tO3StKgiy4xzD1qDtlHQSmIWuCgxcGsJkSSDKyhUrVwQuQVm1UlBFefdd9pCloSxVUf096lcQ/MvWeluY" +
            "/D9caGdnuX3GBsZybUzVIhnPSeqprG5XnG5EkLBKzur3UQAkxDcrwsNWhq4MlWTZkkD/gABGkvEDwY+BgSuWE0mO8t1V9Gjl2rU8" +
            "KpIQrmd1BrUpgHfRW6PCvGz7Pf7/LszHrAOZNgqrKneQi0CHMjnturiWNiJJblURJMSlK5TCQAYuCgz09/dfoiuBXCgikgWUWlbM" +
            "tZKCSlGRUkMjsDYfuWDy0z3/XwxVe1j47UzN4ByVncUiztEukW+J2qzPppJVFXaVTCtaVxnksqVLQ5biLyLphwIf/QO0YK5YERio" +
            "AryCkxVRrwxThVWFdOMyD4vfPfb/CkQacny8/9RoCFUlhZRJSi3kLOdQ2dXISOnUmKeNJCLGEZEOyx4lksw3BoRokQRhusgtrIIk" +
            "PQJ/KZNcDiETWVu50sdpQg7K/xl01BK1cfVr1tSk93++sQtAdjNzDY+nECdVVkmlTY0mm7p1Cz/X78Cqijh1tTbJFWoBKkDSD1zk" +
            "EiDp4+MzA0n6M6BMApmNFSThCS0FDQsLFNHuSgyP5MqtXATkBmJDeET4wvGDev/fV0qTCWt348lxirZ7VOqiuiynP07lBpW8IIMZ" +
            "tkKfAEhUREYSQPr5ePv6+jHxnYOCMBcuWLBAgVbLqTKyqhoDGlyyABgfsTqDkHXh69Yt9xvWpwfp5f893WTluOUpGRkpCklMTNQl" +
            "SUdLW9WVnAg1SUkZCR/7CXaR5Mw5PjMZyLfeUpFcuHAhJwns4PNAgRA+LGAkVzJ7y6Mi1MuVuiTD4ZMNUduiFr30JMSzPXr2/L9U" +
            "PaBjPfMFO9Mz9qbsTU1RekdmWLFXcZfIH/lhkjCp2if/4SJIXd0hPlmWLw9cAtDIWQKj+XN8fObM8Z5DJGf4AC8GE0nKaukn/CmR" +
            "BM4LFwp3ShjlPx5t7buKz5cxolj3jYyO2vz2y0MMuxt0/7+lmmPCUtKZX0wVlRygSGePMShSuKp2jTpRqqIAIAKczkiGLQ8MECTB" +
            "ZgLJGf6Abj4DRiThyfnz5xHJ+SCMpL8eUbnTlSTw+Sr2tPQXojCvGb4O/i/WvDbMkJVB/k/A7DVqA+1vQJSJibJGxnOFlEhK7alR" +
            "PFbVTzJcKfciiT6PlwQkkgzNQkFyDifJGesHCd8dKMe7rHarTXLNGvpLwyP4vxeLe1Eb/e37IMXH/uux/3QHaRuRkoiTiwhzt2ou" +
            "VSK5i7cCAMTNIFIBRwSqCnIqfbyHSlL9BvMKloyQdZ3PfCIIqqCvr/+MGRD6zGdY5yxctGgRYPP19cWvBgT4kZrOXygJfJs6FArU" +
            "EfTcVCHiqeaWLesWTujf2+Cxxx77D24f6WHQKzAxdVdMHA3b0Mh4fNwuBUecI5dPkaOFd4zQm/irE497+Ej0Yit5IhIgk5wzj2TB" +
            "fHKREATNnIkk58Nz8LnvzJl+/vPn+6A/neMLH7yB7vw5SN/ffwF3p6Dd9LYkYEmIP8cnol7GMpwKhuGYaQLP8PXwP7bczeY/e7jP" +
            "NDJ1NwWl5PM2bty+KwabSWNEXwDLIjHQkcqqWABYJ5Fk0Q3XROnRvUIdRVWcSJKz5BEPE1A2RtLHh9IRRtJ7xgywv974pK8v+5K3" +
            "+B3IUxXiYjQkTC5+bZGslczKyoWgiMgt0Vs3+Dua/Wd6SzAl/aJ3R++I2bJl167IDeErlryzBCxP5I5du8k5xmCLsDjz0CVJr2gd" +
            "ktyq3hOjqIlLJAMCQNl8gYs3yQx6TyR9vL0lkoDS3xcxSiRBNyWShJFHuaSHCxfqI7kc60Is+gnjLCMBJpilyMDxA57An83jj/9n" +
            "+cg+W3YDo4jw8IjtWyI3hAUE+M58++2w8K0YtcaIqk6M+qxDhKxSGUc0AoRzoCtWdF0hQahcJzIL0DAfffLGtLlz5yKtaaSQjJzv" +
            "W28RRB9JLf39pQf+ysyFpzFCtBSTF4HooBP+95ZPouaR/6j+EeNIcJEQuaxZswZep2Hha9/x83J39wpYtTlya2zcLkgd+ciUYqBK" +
            "HBuL2EbSxq6ZVIHw3Xd56XRVqEwyYIm/n3cHJN944w0FyWkoXiDwAUjSp4LkfGaYwbMuFLZWi6QWzlAeotFLNHzDli0bViyaMOhx" +
            "6YDvP4DkitSYHdu3RwLJFWB/wBqtXLkicLrrJE8f3yVrI7EtbgdvFdZLUp1BgqUKvZdBXSkZVQkkJ0n5fkCgv69PByQZqjnTvGWS" +
            "XLy1SIIBRhs9zVtkMwv1gVQqJi/sU6IZviF8zYaILdHRYe5D0c727Nmzx0PvJO1TdqPeRUDcwvK66dMhcVvu7+3h/udJXjOXhoWt" +
            "l4YcaZiDpx6qrEOQDL2nNq7SFta0QyRZ5QbLPD7zKTTl8tZbb3GSAA91bZrn64ykJwoRZA9k1jwQ8vTxlWInlAUL5mJMrANTWTdg" +
            "xbwV67Fpb2fsznUzRxrDz+khV8vHDH63MzUmfnf8LvCDkeFhK+HHOMfNbepUj/kQ1k+b5PzSlClegeHoPUA1t8u1uXXrZZAbCGNX" +
            "Qhw5wtEmuQojHinBn8+DUn06SeKDaPGjmqSHh/wd9CUQL/EM4mSJDBeBkuWgMlCmmZRqRlKT3s4tqydBqmnw+EMM8zGDyWm7U1PT" +
            "8CAyMT4uOmrtsiX+3t7T3CY4uLl5eLz254n2dnZjX1u0Ihz1EEiyKjlrkFOQDO9aiLNKj0gkl8kkfSFQ9ZZR8qyxU5LoMachSA+J" +
            "pBcDLL48n7tOHZIMp77kZAOfAYxOSIiN8nvuiYfavK5PTcsASaVSa3z8zqh1oUv9fLyd7Z3sRo6fMsHZyX7UKKdREz39F65hUTqQ" +
            "JO+4Wkny12KUcxCUkEAFSyGgndxi+r4h6RcQoi++7qlwlQwaBEVvMISvvYlCevnGGwh4+jzAOH36dA/4hUZ27lx9XlPmCf9r69ZR" +
            "LWvr1ujYxJ3rXhtk/Bg7wX34ZEhKBhN+opyYGLdtY2iAn+dEIGlnbzdu3OSXJ75sbzfMydFt4bJ14dRbpXaQ9yapDHI6JRmgTRJU" +
            "UzKNc3zuSVI2rhjScpIstp2mJPnG9OlMOTsnGcZISs1A0Tu3rAtwNXuMAozHuz1cQBdykGlkYLFqnpiQsHVjqJ/zxPGgjTbW1iPH" +
            "Oro6OjqOGvb8MHvPgLD1LIfWgtnFrLFjklQaoDxESdJ7msLJTfOcpiRJLNUkX/fwcFfAnPbaawBT8R0e06dNnz516lSIA6ZO9/AQ" +
            "dSQdohLPMDz82kBlAxYfQDS7cwsrAnV7yEiu1yGJu5B2Rm/wf8vTfaKTk42NpY2tnb2Tk6OTvQ3IBN+QUMz+N0TIEMM6I7mqC8K6" +
            "P/BMaylllD5+fgv9yafJ2JgOMrf3phd/jj1LDhGCHQ8PD1dnZ+dJk9zhEYt0PKa8+eZr7krc0zwmo0xFmOyJN6brmtlFixaR56TK" +
            "LDsnh1g9LEyUDla4DehFZrbXw7IasXdMBySjo9eunO/p7ORkbwswn7exc3J0dLCzsbS0dfL0XRrqv1Kysah0Yb8gVu2MZMAiv1n/" +
            "Ckl3JOns7OoukwS91CLpNnkyRHMKkm/MmTNXT6q5kJX0CCeEsxSdb9jAGmi3RG9Z62VL52C9ez8UEe2TKXpIJsbu3Bm9ZceOyGUz" +
            "3N0nQfQKAC1tHBwcHe3tbYYOsbGz+/P0QIWRDfv1ZlUiiflkyLIAv1kdkvREjj5aJN0ViYYEElC6MTPr4TZlytTX3FFbp7GwFh5N" +
            "dZsMYbkk7PdKIa1+z0lNuSvCFD2XkVtid0Wvc7fobdD9oSA5NCONc0SSADIuMQGyEdTJLTuit0auWOTlNunP9qPsbGwsLK3Byr7i" +
            "5AA6+scRE7wWBWJjE2Ve+o4cu0oRhHdJUpVnFrbWYSOWrzdnyDSRvfdkuQcWCMArcrX0dHb1wO90d3N9ZZKzYIkmFr72+p9fg+TY" +
            "w90dcb3B2Lm7MkF36U5GGRFjPMtk3sKFCxYvVmonhmPLmHLyjq4NGyK279q1O2X3Ft/BkJw8+PBnpC7J3Zwkr5eHB/q+7g65iN3z" +
            "FhYWljajHFxfsbd7Dh7aTfFbGkrdVst/Q5J+nCSPdn4RyQnOMklndxD84qQpwOs1Igkq6iaTBBuLX2F435iOHzjIOdIhp3zWyXun" +
            "RWcZkMRKSXR8PAT76yb06/GAa+3dDMZkEErguDdV6OTuxN20h4WzjNy8ao7nJGcnO5tnwMgOtHYYZQ85poXZM8+NevnNmYvQFwYu" +
            "+VdICicpo2Qk58yRvCEzrZ5Sbc5DQdLdHUi6ugK4KVNewU9AOEkUjylgTfGrzLTCA66RrpPxHUY+bigekIZOp0B2/hw6OlPUD3gB" +
            "nhynOAYDncSlI7RJLy56rftTBg8HyVQmSDJR3ovEWEZtjQwP8XKd5DQMYldgafFHG/CXNs8984enR9hN8ApYFbhyxfLANVKpbnmY" +
            "Yhjn3gopa2RIyNKls/z8ff14LjmHTjw8tQTTQw94xzGCTPKYRh/d3MGmIqpXnP/MMIK/BCMKgtDI2v75z6iwEyZMwAAWPri5u0NM" +
            "9JqHx2tgg9/wcJsmigso01HmzQW48xfyHs2F/oHCykbgYqAY6hvdnZq+O9z6AS4EIpIZnCSNYklrAxUkKZNas3wGJCV2YGPNQSye" +
            "tYWQdsQgc7SyHvMCgd6a9es5SyD5q0wrkVy61J9aXjsm+bqnFw90BEkWtsJHd/KOHkiSrCioH5AE9YQYHFnC9zDT+zKQHEckQaYw" +
            "wWAW3pCgBzpNrCQwmT9n2nRuZ6kZTElyK23rwqsx0lKjLA0eHEn7g2qSKQqSotGc6nMbIjeGzvB0cnKyHAL+0tzsqYFDnsNc0xJY" +
            "2jp6LFxJUR1riPwlJJeE6EjAHNYmwEiqMcKPl0gyO0lg3MnPgbFFkhOdGUln0kTUU1cez3KTyj4BhuPHOY6H/53x4ydMAB0FpwmG" +
            "1oNlJ1MxRkJhD97wBu3kQe20OZwk9uZFbN8SvXMXv7UGLwfb7dH74SCJxboE/SRp6cq61SE+ruAvh1paPGVqatIP9BFiWkuLZ56x" +
            "c/UKCINIdv369RAOrAlb1WWUSwKYKooJWCqks9adzki6C47MIUIIBPpJWQiSdOXk3Cm4mShhBPWj3wLgXn55/Hgk6eTkzM2tKxaI" +
            "UPA1wBiKnBNVVDTb4qkJK+URyV3Uv7Y7EVRg1/bICP8+D9S6irgVFRJJSouuaS2Kar/cOv+ZU+yftxthaW7et4+ZOQSz4Dmf/+Mf" +
            "LYY5ve4XELaWNeqH4UaWlV0kGRCgJglRz3zehMWsq9c05h1l68qMqbsIUrmhRV5y7CooO7/88oTJE+BLf/6zmysFrsymAkJQyPGc" +
            "5wQhjPPkCVOmMoOLeQqzsRgyswBoBS/+gHXlnYgpqYkxkeHrIsLWhQ16WEgmdk4yPCx00Uz38Xb2Ns+Ym5uZmfU1M7e0GWlnY2dj" +
            "aWfv7OX/7towHtx1lSRY0wAZIyPprySJ6QjVwL3+BZKTJwNJcpS6JMcrSTJTi1UgIIm6OWXSFHZ6grHvVA9BEpssJZIpKfFbMDOJ" +
            "iNweETXkQeWTIpdMTEhIIJAJsXwJBDOuO7YrN8yFY9IQ4O81yd4G1NL8KbM+JsDS1tYJjK6NzSjHafMDgeDasOW0+KorJDF2DQhY" +
            "toRV7Nj7+VokIaLx9JIjHrSC7pwTvJeTER2SKBMlnYSg9hW0sRMYP2dURmZh8XOOEfiOo7j2FfxmMLDOmKl4uE11I3MLDnMeA7kB" +
            "s5D4OLStu7azJDNi+44dO6MHPJC4Z3jG3r28UIfVHWxCJx/J2lvZStUtURFAEudIIyJAJ0Pxp+4/383JDtJL64HmZiZ9zKxtIMe0" +
            "s7ezGWbn5OwDZjYsEIiuXbV2bYfluVXSMNWqJSv9/aWTLdDJAH8qzPH+DXiM6uCudJfuFJG6O3Oek4SCgoMEv0e+789/ZgmHEOA1" +
            "ceIkJM0U8SUQyIvhzc7O7oUXXnqZkDq9ZG9v/wJiVkZJmMmAVk8GnOgvGUjMJzHc2RUdGUHHCfDj2Y4ZSXivB3GAOXyvRBKinQS6" +
            "CEneB8luCmAk2boACE6JJIjf604OtrbWlhbmv+/T18zCBqyrE5VobezdZ8xfshJh4cxbR+eR0uNAsR5Csq6UUHrKJAGkp6cKJScp" +
            "Ip5JkyZpk9QWObqBj+MgcEW1tLeDN5KXxnOSL4C8hCSZ0+SCSopFocmcZNgGTnJXzPpw+rlERm6P3rFjF66amvAgrCuQlOaWExPi" +
            "EneLXJIW0PM+LE5SnH2sZD9y+Hl7TXNzHAapiAUYWYKJJhbL7aPc5/vjkSOxFF0e77wTKtFbS2eSikNmmSUaW2Lp6anSSXfyiPDB" +
            "08fL08NVuElW03EkgE6ODIeTlG7IEAEaIwmq6eTo6E5PSTJq1Cg7QdJecp3sD3N0RPTjxjtioRZIIkZ6WYMtjQ5fs2bNetbxEx3D" +
            "MpLUXQ8igB1Ow1nYxJOCcauyKBAt3xHAdwaspqOAsLDVdFyFQeeyAL8p48eMet7S4mmzvn36PmlpQ2L53DB712l+IWIUde17uL3s" +
            "/fffoe1Xkj4uYQfMKpYQAkEe4sfV0hv7srwh1gGdRJDuLP/AfHIK5vtoQ1/GDIIjdHCSBAEjO8IHD8bajwXDaU9GdiIY1/F4SieB" +
            "dHBwsB+L30AqCWLvBHAdQV5xhO98Cdyo02S3yW7Tp/sGhkXSDqeILdvDAyH8Wb4cYHKSFP2kZAU+AE85PDUtJY2RTBH37cgko5Td" +
            "rdRtjpMw77MhZV6TWfT2a27jXwCramH+VJ/effpaWA61sUHdtHNy9w/kJIGlWLpDvVdimdmSJYplAcLmorr7KTrqvKdRZMoq4qKc" +
            "OmUKKSVQcUYr6KRDEr74CmiTTBJYATMnHuG88JITkQRwI+3s7B1I4POR8MSwUU4j7dB9IkiIgBwdx/8J1HQyBD7zfJeGRbD2gTA2" +
            "nMDDnw2R0YJkakaa2f0/fh6eujc1VZckH8uK2rJNHh0gkjgJwsfN6UQxNAzra/PdJtqPsLQAI9u7R28Tcxt8mYNm2o11m+/PzOva" +
            "1aGh+LY6VDKrIIE0f6O2rvCOul59xJmIjy/mH4yfVJ7zcJsy6RVuPNFHMkBjHRQGE/sc0DAyk4qPHWyG4QsMrCrxs5dJ0iuPBEmC" +
            "ao6iT0in7ewdHbGu5zoZTOt0/9VsD2lYIG+3XLx4ceBy6g7ZQpklgMw4FmbQ+8GSjNMiSQN2Ekma/sCVLOFh1AyALi0scNEiHJnx" +
            "93YdZUf+sndvmaWNtYObd8CyVfAf/mbAuXo1r5rz/Vc0WO6vNK4oAX7S6Rah9PYSZR2q02HB252RBBMK2cIrEkmHUaPsOyQ53nGs" +
            "/YiR9iQIbAx85N88YoSC5MjRo3kY9BKGskDSbcJkNw+s86xgR81hgewwkyoFiwMDw9etYyRTUlPSMg6eOWh833VyqPCTVHCNhf/4" +
            "gZZiMyRrVl6rWLoqsn5AuOjtt9nw03xPyDEtzM2e7As0McnEcoHN88/bufv4BISGst/N9oAgy1UY3Cp2sqj0kq/9IJiom5BQoinF" +
            "XNKTeqrcMACa+GdnqZLqJIIT2fvZcyPLv42+7OBAyggPgdlIe2ZQQR1HjiCUNowkoGTWFR6OAaPs5Agp5fQ58+YtDGONhIHwKR1M" +
            "A8lFEAIFrgjfABFFfHw8/DAzDhYUl3jcd/M6NI1I8v7I2NjYeJnkzmjVLgGZhdRqhQSXvr2IT0PN9/a0t7F82tzM7EmTnj1MzC2H" +
            "gve0wezE3XP+EvKWqzeuXhb6vsg+FD5SRonuMsTPTwGTHS67I0nPmUByqpIkhqGdkXSSgdOXgQ6ZTQxXuXe0BeOBJCVhdhc+Asmx" +
            "jk7wW91BHxdSsXVDeNgCpIjVgjfQui5CV7kC+7TAS6akgkYeLDhWuvu+HzyrSKJSxquK59okcUoSSeJCqpVIclng0kWLxKKcOb5+" +
            "nhMwo3z6yb6GvXv26WMOCYkduSZnz4Uhq9g+5XdXrVV3uWqr5ZJl7MQ5QEKJScjrHhi8+uDEgDudcnSZ5EQFybGgdCOJJISmHCWS" +
            "tFGTBKP7giD5iuufnT2mv0Ej0GErAONURtLDg+qwb85b4I91gi1bAaREsrDPvxGl3r4h67Q0RhJvUkI/magkGR29HSmu20gb/cS8" +
            "6/vLRGdA4NJVYaEUv0odL4vedHe2e/5p0EzDngZMMdHM2jsBBb+QUNyM/e7atSuX6GaTUuzjj5t5gGAIdQ/w+NVzkof7JM+3AOVr" +
            "7q9McpfadTC6VNhX8oz2apYKceBBzngn+gYbW4kkS4Ulge+hGMjeyXnKa2++NnUedn2ELZjr5cZ7DLC2/sacOdTMvmBNeDgmIXRK" +
            "mQHW9djZUvv7TXI4Np8rScaxFklxTQTq5IZ1eAnLZjbHs5qtKgrjNnbVSiwnU9AjdYr6eb7mZGNh8XRfk949epiYPG1JkSH8TNw9" +
            "/QJCQTPRVb67asmqtRSoKtcM+jOSAQHAMCBAmYx4emLVHBs+prhLUStFPEo/yWMcjGRQr1hwI4DCI0GSIh34V9naCpJaMoKMMHJE" +
            "mbkIB35WznebTGde2MzlNhXrd64eHnhyuSYicstOloEQybNnSxc+RCTZnXNAM3LDxo2M5NpwdpXHKsjy31eQlCa/SS39ly3z9xhv" +
            "b2HxJLLs3sPEwtKSvb5BlXz8l/B6gQheVSvL0Mb6+/n4BuCcOvCcIZOc5sHykC6QdFKU4WTdhEeCpJ1dl0g6MZKLlq5bF758/jTR" +
            "V8kPO8eOHeuKEe3C8IgIPHLeBSopSJ7bcb8dpSCpvmcwlpOMiooCkFGRYpcf/HqPBT0st18GirlUmyS2uwQuXODr9PwfnzZ70gxX" +
            "w/XuY8HyM/iJu7/msyhk9SpSzWWsOLDyHXGihSz9Q5YSRj//Zf6+b8kk3adNE40CihMPNUhWsCOGSpJ2KpFIQpgzcoTNsGEyPxb4" +
            "UDYyEl4UEyf+2XXOgsCVK9cG+Hl6eHqw144bOmN8CUCe6eY2L3BD5Prt2/GuU9yAAyDz88+cLU253xGPmiTLJmOVJCngkdeOr10F" +
            "echqsXEeUwqJpPbMsK/7hJEWlhbmffqY9ACWkJaQbjiDyXL2CZG2ysE79XLekIBZZFj9lqzy9/fzlUh6Ylequ9yLcw+S9lr89JMc" +
            "oSIJSioqBJhFgjX38V8VAR5gGqsvMZJODmNsbRlJV9dpYXih2/YdO2J2xaUkyiQzej40JLd0RFJxd4CKpFIrQea94evr6T7RDs8x" +
            "+4GV7dabSuyoK/DBycOf5aRUAFJZ2CUBfjNQJf3gyQBF0c6T66SziiVL/fWQ7Fg6IYmFdGGRXR1dvZfB//O7s6ZNUzSbQE5qZSuR" +
            "9F8bTlfwYakuMVFBMuuJh4Ck2DG4JUpJMpyTDFORXKYkSYmlCGPn4YI5/xlerk72Fk+Cke3ds0dvk76WeIiJMtbZc4Y/lX+YZipJ" +
            "zvBj5pXm1L0VKD09eR+rQif1kbTvCsmRIzhJGeSwURNH2bHCz1gnJ0//99auXRIyS9R6/+zs5Opqb41iN8wWwidXdzzsAZ3Ew7/Y" +
            "uETuJg8iyYLe958ktX4kJlITD7usTop4GEmegrCFt9LacuYolywTJJcsXRoCKLHmgxEsqxfgahwvz/E2z1uY9+trCDFXD1BMqq/b" +
            "WI+yd3b3mbVMMrKydeXNy7NmYZLqzU4qqXj+Ojtb1j54VJF0GOs01sHu3gI8R6jqATaqvMXVw3fJ2tWhs17jxy/w97o7j7W1HmiB" +
            "MzIA3c7edf6SVUvY8nycYI+Lg8j1oSQZLVbwcpIrpakB1d0soYIkLiojhm/LJOex4s801/E2lhZPmoBeGvQwNMcfBZ1/2U1w91oo" +
            "HUhzmkDSh7FcRIOx/NCZgh48yaI+AS2SziI4hfD0niQZNDVJO1Exxz8e/kBvPCqHf4iPwgLYW1o8NRBJ4rmdndM0f37+GrkhMnpn" +
            "XPwusq0AEkiWlhYYPwwk5Qq6IEk/6pWKISwkGapLknbevD1PIjln2jRcIug/Z5r7y/Y2Fk/26Y1rVHti8YedfNnbu3l4Y/UHfirc" +
            "yAqd9AEj6x8QOJ+dOuN5s5eXl7sT2td/K0kQP7+Q0FUBPqI1mv09Nmbm5kjS2hpAjvKY4b+EkdwcuXYramRialp6WhqRPFtaWvwA" +
            "SOLaeu4mgWS8dPGgWKYsop1V8vZ4VnUNCeFlmkDFIk5Uy5lvv80zS2DA9pPN9/efBpGI5dN9e/fGqA5iWQtGc6id/SSfgFA01Mjy" +
            "PRxRp8I5hq1+fvN9/fz4VAifs3pFj3WVSMK7sY6YNbLyqYPdMO0cxE6AYyRHsNq5nXSo6T7fHyxOiJ/fWxRa8Y4R+Kebm5s//XuL" +
            "gZa2ts/bO/vzoxt2N8lWCBITktLS0tLTs7IP5R87W3ruzJP3meSQNAVJDHm0STI/SfKummToEpEFqkjiBiNOcoE/QGAkcd2Rj6ez" +
            "E/5AzFAxDXqYgGba0DGmnZO7J/xo+F8Dfx5GOwGkmDP854ss5C0+ojPRaZK7Vioikxxlb8+OjDsnSeHNMBa8jsCTZuYgX54yZb5/" +
            "SAhwBIXElgTROWJjYQEaafH00xYD4d/r7BOwUt7NTSDjEhIRZGbmoZx8LNadKxlwv0mmapGM6zrJZSFLWV8jB0mP+WrrhZyknx8j" +
            "yc4aQb2cnGwszExYONDbBEvseFxiN8p12vyVQvVpLBaDVx+/GTP84Rezrt405sgrPR2Q5Mf/XSA5bJhIP0Sk4+7us2gWdWkSR2dB" +
            "Eg/rzM1wGuZpC4uBtpNm4MyuTHJrdGxCXMJuIJmxf//BQ/kFBcdKz5WXDLrvJKn7gy9YTmQVdBHuSEchguVK5bByKK66Rn54cgEQ" +
            "ly5Ffnwb59tvv60c2vedCQJMkaUz6KVZP1PD3+GIvokZjwWxxu4bEMqyVSQZGkACyumPG9HZBCWeT7q6uuGJsy5IJ6mm4yB46Sii" +
            "juC342iI05QpPrPeeecdKvaiPvIeLicbGmlCjtgUauPkOSNgCU+lQ0OxeLl1Z/Su3YmJSUmp6ZkHD2blg3E9d+5cqfmD8ZMyyTgt" +
            "kuJAi0QarMOGgXeUJAMCVixTkgRtVJZ85iHK6dOn03odb/ex1hZ/eLLv73qy8KevhaWFBbKErATYwQ/oHWosCUXFXDpryYr5XrzK" +
            "4zkJG9BdXZ3U1lVkDrokJZj6IfLq+sRJk9y9/RcFAMeAWfCicXe2pyI85r6WANKCxNLSAjj6+fn6LQONpFszNm6Mitq6M3ZnHJiz" +
            "JLCtWYcOHcw/dubsufLyUouHmmS4iuQ77/DDYlod6L8kxF8mGTBrlpIkjZUykuQy33Aa9scnzcDKUlW/txmFPzZ0XOLjFxACf/Q7" +
            "IaEbN2IJKWSJtJDQE88nvaZNY1MBvwFJHuO4e3vPCIDXDZCcNcsP/2hetbXEMIdjhH+fkyfrSFkiSG7evBXC1ti4OOzeT0vLQpIA" +
            "8mxp+fkyiweUhcgk43dqXVvH9pyHc5JsYctKvpGVDCstgVQYVK6T+D/NSj5sBfacaV6eb775Jt+u4+MB0c9TfUz4rUgmfZ4mh4lJ" +
            "Brzu/ZYuW7Iq9L2N761aHfrOshBfH3685c6WJ7HmVy2tpIMqveZUL0gkTs3JkHTMIEMwa9asGe/McKdIFVNGm6eZVSWMGOcwCUBz" +
            "Eco1cts2iHZicQ4jNTUtCxIQVMmSc0Sy20NNMkyXJHkzdu3DQl2Si/SSxKW609zRB5n14Ydthn1wjYENGjx395l+S95dteyd98EP" +
            "rXonFP4ST84SPKT3tGmevOYik7RnNbZfQhJ+x0QyAj5gVpctW4IkvV93YmcnOExo1udJiaSdM0bTzHUHMJIbNwNHJJlAEzWQTWZB" +
            "vJNfcKak9EGQtGYk5U08QHJnxyTFOiwe8cjbdam4NktFEsmyZgJtknxzCvg9JzuASSx7UChrwUo/453d3/APxKIP/q1gYUMApKe0" +
            "j2eOp/MkdflVGNYuhDiKcPWViZNmgDFfuugdklkzvF+ZyCvoFjiIBsI1EvIOeaQsIIQ4bgYfuQ0TSSypJAHITARZeAxIlp87Xzro" +
            "vpNUjdxRZ50enZRuqxPrsFauXMmmHpfOXLQAmL39NoQ0b/suEgLuEmIHf7ZvE7eVz5nj7eXpOXPma7hPDt698QY2sXr6uAPL3/+u" +
            "Z0+6FBsPMlkg6+zq4eW77D2eltALhlBiAkIjeGzsTkyAOOkr5HQk7NjbEeIc7xkzAMu772LMCno/aeKoUZS+WJib9OnDSD4JwZiz" +
            "Z0gAi8AwEFu9OhQMK4LcRiATkhIIZHomgMwvLGY6CbHrgyKZKEjuilZnIYxkOG+sY9emoLDh1aUzFy6USM58e9HbTCDymSXdzTLT" +
            "921amku1Gtol96bX9OlefGgHjOzTVMbrjprZm7VxvfTSRHBgM5axYy/4IQYwljh19zqSFDrp9ItI2mG3nz2mFxjnAEYkRCRnvP4y" +
            "+2NshlqYGfY2MTFhSmlm6eTuF6CYnWceEkmSRqJtTUpKSs/cn5md8xCQFOdaGLrG8wK6kmT4GiAZFsq2na9l1wIyV7l0VgDLH2cS" +
            "zJnkzbzeXEA6OYPvnJ8502sa7bvC/N7bm5GczrvKwek5Yumnj0lPyWPa8ODHY9ocf9YCuwwLL374YngLox4xCuvEYDqJ7N6+A5Ls" +
            "KSzmgb47gyd+zWdGAI6pCLvq/orTRJoBxZYV4NiXTKu5hb2nTwBTRz4NwTCiRsYykMgxKX1fVnb2ofzCwuLiM2ceHMk06uNJ3E0V" +
            "9HhFH490BwHe/CcWZL/3HrsgG/e0LFsSsjRgFm29Royge350euHl64uX7Cycv2ABuwrCF57x9vJ6y2cakPQitcTlKWzrhquHh6u9" +
            "naUFtXCR02QldnRlrh7T/LHewydmQTHf8vH28sCtkh6Ekh9q8YKbvf6QBxji1+1JgyfRfp9Z78D/yLJ3AjDzeN39lYlO9sMg7TAz" +
            "641N9ETS3MzSDvQxYLWoV7BN78iRfCSGOxjsJO0D2Z+VlZ1TACCLz1LsWjrgwZFMYSSVHVnsVIuurguVSL7LrzpfQSSXhEAmyUJV" +
            "yPrffhv9Il258/aigAB/PBUBwCBvgrp6er711jQ2Zo4ksdGQoQQiHu54amRuYsI2x/cwYRV2+PlPdMcoOITKaKHMY/p4vv4at7DS" +
            "+aSYrdNLkppOhFOFYBUUkiLQZRCwwkuLLQGzszPHWQhG0szcHDhicivfCA7qKEiCbSU/iVErkNy//8ChA9mHcwDkmQdMMvHeJFcy" +
            "khuXiXvrV/L9VkuXIMv5bD3ygnnz5kEi7ztvwfwZM3xQTxHrzJkQXGiTxGlvnOWHRJ8PtOKYtLkZzzFN+jxJ7SLYww65h3/gMmbk" +
            "OEz8c0T0yqZfZZJUZVOCdGZT7O7oqf1Y4eGdEMohZ3i//vrrr4BK2uH5qSFgNKRgx8LSHjjqkASGnKRIQBLTkOSBAweyMg/nFD5o" +
            "kmliR6+aZJREct3q93EghEjS/9T7778fijq57B0IYJdR4Zw3p/JdOt7TfIXXRJkxA+vgPpyklxcuQ8YhyCkvs11VSNLDywuUw/55" +
            "iycNe/Skg8webFYIDaP7tDd4Hoc8wWnijCybxYN3ns7uojxgLzwmCkscKb6Rdoj6sZwjBPMKUMjXJ02cOHHSeBumj4aGALIv5B5Y" +
            "l0OrHvKOsKvMPwrTujVWhDvp6WBcgeShrJxCmeS5+01ySIYwrx+k7I5T+MktPHjlJNetDpMukghdSjDDqECKW61C6YyZkRQXQvhg" +
            "yjGT8ZNFWpHshQt0PTz+/Oc/O9HiXFfnCVN8KZ59/aURf4RY9ndPyFYWYxX7l51AR0K4z8JdBDNm0BG0uyR8AB1pyqcjBNLJma+H" +
            "pWLbO++9y0rl1IVA329n1rsXN6smZn2ftLAji47lq3ffDX1P5R9RtsWKigAGPOn7MlEnDzOQGLuWncd88v7KYB2SXCe3apPEZJKT" +
            "fF82OCwwJ5LMwMok9V3DI90UgJs83GkHkisjOWHChKlTp3uxtMTOcoh5H94IAyxZIY+M7IxZ7K/185sVwLq2kIanO28NEUaWGkQo" +
            "DnLCLlt3dwXJACIZgPEq+x32NmakjL179yGSFnbOnvAiYZWA996TXCMjuY1JbEckzzwgkgNSdUmKe1+jorZv3y78JMjKUDE3Jw51" +
            "QqS9K4rl5b5z2I4A9I4QnvqIPR7URy4WQOK9Z3wjFSfpPGGy29TXcFYZnnN1sLPs38eE/Ru79+xDxR9gOel17xl+AWRhA+heZz/s" +
            "Und351UD0kt7J3mRpDN3kD5oG/hdT6Bm74JZnTTJfRIErE5OluZcGw1744Ihc9RHppD4v7iRROLIqgHCsmIGIpEEkNy4ljGSPR4E" +
            "SX4DbGJ8fFys8JPYgL59+5YNEknmpKgba6VCI9nV9WKuCiuq8OBNSYAnvnvTm6IczxmcKV06ADoJ1EgrXXEMgEElecUJQlnQlR78" +
            "TLrPk3RaMnGis7v3LMznMSUJwNKZYnyETK2ThI/BxcrqjFmzSMOoqAjqPMMb52cn4rEVj1dNMMzpM2iQPZ7GkF1l/4uAMUoYVQlk" +
            "giQMZTr4yZwciHdII9FNXigfcp/9ZOcko7Zs3/rrSHpSeCqTFE9IJGnlNZGcPFkm+eqrk13FFhysF0Bawln26Gn4JCjmczajJr7i" +
            "7u1Dp1AhActCQ3gpT4HSXbEina+DgdhGJukzE74NOL4ycaTNkyY88ejb1+xpFq+SoF1dLWtjFLeqsbEPLUnuJ9Ukpe6PqMiIrRvW" +
            "yjfab9xIySRkJCqS/rokIdTBSs4cDw8q6LwxzZuR9fSW97RSW46HK9NCHM0ZO278OPjgiF36oDJgHLFeYNaH1356GJphPXsUsHxl" +
            "0uszA0IC/bEhD2t5S+nohS9KJ3X0xG3qNCSEHyhYZdqL7nHK669PHDVq1HNmhj14/vgUHnY7zcCDZtR0XpIDkFwTt8lWVQmSoQSS" +
            "YF6zCwqPIcmSkrLzFy6UWzwYkmyRpPCTchGdr4pYC8oYxso7778TuiJMcFy6lMICaSMru3Jnxvz53r4zZqAu8nyDrZ0Dp8k20UMG" +
            "x+7VcZMGnxDlOIdx48bhNgBHYomjxK6vONpCisnLBd27U7fIc3ajRk165RXvWTNAJ2kM8L1ly0KWziKcPpi5egufGMBd4zKqEEmx" +
            "LoRDo0Y906d3DwBpiFFOH+DojjaYVDeUUdxIUWrstq1RMsiEBLVC8o46JJnDIh4keeHChXMDDR57gCTjkGS8guRadtnvak4SE8l3" +
            "QsMUJOnSVfXSFR8/dg0WkmTymqfiiivl7mTcBcdWkqN1HTeGkRyHwpaMoZF1Bl9mZiINzPTqYz7E0s4e9XKSp8+ikFDeLrb6/VAq" +
            "zfrNmjFjll9IqLLoHUpJKPwrpUDIztwQr7wnkn1N+pqPcPbBdfqgury0qiDJvGMCV8ZYBciohPSEdBQVyTIiOeABkoyPS8AdWfG7" +
            "pB50xa4IBcnly1esYqZ1aUjIihUrAvSQpLo5YZw+ffobnq9jxZyRBDUEPZ3u4TGNTQcrtHLcmDFjmE6OGU2K6eTk6Oo+aZKzveXT" +
            "ZiYmIhbsYdjHEtwlOszXIZgJYCt/Vq/GfxSFQfArNIQVEEKk0AV0krVxYdXAgukjGda+ZuZ2nqx/6N13MekgiDQHzMrkvL6qJUnp" +
            "sdsqfv65MGnfvvR0jF3BuuJBCOQgaF3PPXX/SdJZMzOuRBIjHrEja7NorJNuQ+d1OuklvwR0MiBARRKLdt5I0ovrpMe0aXSS5THN" +
            "y4uvMp762mu0jAUsLt+KPAG10h6CU3sHByfHsSAODtS8Onask6O9rbW5WV9iiSX2Hr2ftBz23LBRqJbe3r7+S5a8u3EtNxWglwGC" +
            "3ntEkD0O8KOOOar8sLPt3r9Du2piZunkQ3oL3kNSxq3bJNH2jFwfE2JL2n7+358rYzNZiecAq9WVcD9Zev918qBEUuytU5CMApQ0" +
            "FKImuUomiWdaIVokWeCDBpaR9KKazptv4Ep5d0XdnCeUfCzZdfK4cS/Y0c8ac/qRuPBozOjRYHIdcRcZdYqQkUWW3XubmlsOHQng" +
            "wcp6e7/uPWvRIkWxIlQpaFpn+VGLLFZ9sObAXg5I0twGw9UA0Zkjk4zVF6rKHLcVN//c3v5zezGQ3L9fQfIsFgYeAMlBKp2Uppql" +
            "vXVRRHKDFknFvRC/jCT4KAmkRJIl8C/jlr8XRtqPdRprR7sdHCDZsx4+3HbMGAcHtqkMx2oN8eALhQp5z4CRBSvrCTQhKvYLEWf7" +
            "lKLQFNK7rGEO+/KcUR8tTAz4bwfD+qQZcgzwU2KMokHurawgp8eqIsiEqMym9va2ZoCZLkjmHKajELKuD8JPKklK8+m71CR1rWvX" +
            "SM6cqSbpRSSnSMK2loFOMpJgXMFRgkISSdDDUURy+OjRox34FjN7nPjqgyvVelCF3bDvH54bNgxYjnKEvAQSHB8/bOegCvsMsLLv" +
            "rlr27jt0bEUVdshpTEinMdTB9U92zqKYw70jnlURyA5JJsGv1bH1yLGprr69NVGL5NnSB0RyiILk7t27KZ/cpdwlySMe6UZtZsCW" +
            "sM66pWwyJCTATyvoQUGG/IOIYd2ZTk6VaU6ZAG8TJkx25S2r42jjA+12QJ0c8cILo2lwlXdRIQ1gaYL5PNDAqfdBeI5paT3M3mnC" +
            "6+7e3p6zQpYu8guAANYPUop3Zs2a4U1z5Tgea8EdLcY6hn3N6BiZ2qtWr97MGjoYSRazYpyqmztCwLq5rA04NtRUVdW1NSUk7OMk" +
            "sTIAOonFurILFefv+1yIInYVJOOUTVliolmbJItdZy3rnKRc6mHZiJIk3zv+MsiE8Y60t9N+LIWsjvZE0pZWOAxXjKuyvSw22FDc" +
            "FwNPgPIYKObvLSzweiGbUfavTHKfBdZyBqSU8B+8x9NHd09PPLe04GVcUkgTiFdn+gSsFikHQBTVcV4H0AbJMKbHRpW0trc11QPH" +
            "isqm1rrYJAApSBZy6/qfR3KW3y8i+aY+knT/ClUDxtoPYyAd4QcvkbTVnjumhlQLiz59THr3YlNfPUxwiM/iuVEQAE3ynjGLEE6C" +
            "UOiV1xGkOyq5pYmBlMT0NnnaCSs/PgFatZxYTlIndRTFnFgIdEAf6+uqKsvKmtvbmyuikjIPqEiWPiCSqnwSScZLNR7Wx8POmqVb" +
            "7ldjl6QcI/JhrQB/XZCyWfXyepNdmfyaF2SU7GYVIOnEzrKw6Poy3d4xSp4OR6W0p305trbDbW2H0SJna2tbW75mBQc2IMXsI6qy" +
            "2GHw9HPPjbAbZe/8+qxZs15/fRJWyCfir4kKfUTswNGZDpFDcWBhHUHkTQDbYndu26qVPSYmyii3HUZ6TXWVFaVn6yEFaWsq25iU" +
            "mcmOQsi4MpLl5ysuDHwISO5U9y53RpIdawX63YMkvzKZaj0SSXZNgLjfCkjy/jjeTq5F0tqSz3RJnce4hLRvH+noCDerUSfrxNe9" +
            "J03Cfg7argwRlEIfe/fsYWjhRJVVTE42bgaSpI2AM5bnHDjUmqRLMikpNh0CndYGMKzlJVXt//u/P//c3lSxLf2wkuSZh4UksNQh" +
            "GSGTBH76SPrrJSlV67CA7qVN8uUJtKpz/Hg0r2PptgBOkndUYbgKJEERra2fQ4W0/uMf/4gfOFBcuINlPHSXLD/8HTvGHPWKN2ri" +
            "KL7d3G5o395MGeHN0OTpl30CcJZFakBGldyqOHdk6aIUpzKSqI+xVRiwAsfKMuD4c3tba3Nra922JCCZJUieOfvwkJQ39YrtrmqS" +
            "q1fzI6333uEkFwXSWQhvFXjLZ46018r7jenTGcnpU6dTWySfMYdc5OUJk+kUEklOpqXx40eOVk6t2jOSY6xHkD4OAYxDhgyxlFQT" +
            "w1l73F1ghmfEPXr0gkjGsC+yxJsj7EeNZIvqQSG7U7BKhXJLJ29cbUg9OUAR/aN02qGqAWBxnEiyQGdfQiwFrE31VVVlFW2gj22t" +
            "TRWHKtqb1CRLWLUOSN53PzkgTSIZz6xrvLKCzjJK1vHKrCt2YtH6j3ffY+HrUj9/JUkfH7HVCp6YM326F+tSRqRgUanlA0n+GSIe" +
            "dgkLhT14GcD4F0aPUXaRYxbChnOQ5NAhzw0FseQiB7M2luZmuOrZEJtlu5sgS8sR8uCyjaVhj549GUcLZ5qsDVF3V5FOKnPHJHYH" +
            "jqCYRJW5VnSQoJAVZc0/E8eynDNVTZzkAYkkFesw4jl3v0n2T+0KyUglSdrJw0hSRxYnqWNe9ZF0d2d7HzymEElHfnUOXd0x8sUX" +
            "VCuReDVAIvmMJZK0EGIpB7OQlDwJNHsbgm5SFMuuurB8jsbPLSBWNcT2HHvWchQqtawq+wC4GnKTykmmp6fjsxDo/Nze2tRQV1N5" +
            "oQk4wuPKnIKKmpr69qaodEESItezJQzlhQdMcjcnuVMaDRHWlUiGE0ckuXLFcrCugmRAAGvi4RbV5y1vQdL3jTfFcQgnOWWKF13A" +
            "ivdVgXl15PdZoZe0tx/zAry9IGwr7QuwH0YkUZ4diHCGDBoENnaQmiQaWVwF0BfsbA/c3M1G5Z5jiwTs7cz69LGwd2fOUW6TE2ZV" +
            "6GOSrIJJSThtzg6Rk7ZRoIMKWXm+Hh1kc1NN8eGyqpqairq2+tUYu1LZtbD4TDEnCdb1QZLk+ST6SSXJLVwn+abesLDV761asXyF" +
            "srfOH1d76oY8PuJgy+MNui4OUU6dLq7tdHNlPTs8rRw/ZgxfksN3PUA+CfI8rlLHOMfaavBA4Dd00KDBIBYWz1gozCy6VEvsLkCP" +
            "adCbjcs989xzhBrb7Ny9Z/otE1WA1XJLx1YpXGVqKJPkIPfFJlW1/wwOsqGuCgOd/wV9rCs+UFIFdraqua2pJCA1m9zkAV4XKGGO" +
            "8sI5zX3uyOqvrtaxFa8dkKRCOpAE86pFkuyrXpIUwAqSoJaiKgAMX3GVSY4fP9Lege+QJzSCpK2SJMggIjnIXB7+R5p0cwReakot" +
            "XKiWnCRtInXHRhC/dySrKnykaARIEHfDJSapZd++hIQKDHSam+urylmg01xfkn6mEjhWNEMWUl/om0QBTyF4SXY8iSrJdPIhIBnf" +
            "IUm88xVJhqlI4u3FeknOmTfPVz9JN+nOa4mk4yh70MXRLxJJ+zFjGEnb55+3UZOE92BK+2uRxOzFwoI2F0AM24eRHAYvDmf3mVgl" +
            "f++990SYI2atmH+MTeiI5L6kBAhY24FjQ31VRTNzkBXZhRVVEPfU/wxc2xuK5ycwkoVaJMsfJEmRhcRizLNtm5IkvyEN7Sv6mVUr" +
            "xfY6aiJ+G0nO0Udy2rRpClc5ffoUXhaQb3tkJPFespGOjg6jRjmM5Etzh1uzPfPDUCeRFxpXC1BIc7FVhaPkIzw4CgLPmfSkk44n" +
            "6cuQhNg7+8wED/mebt+qUiGVXpJLelLsmWZ0ik2QelSwQKe5pjCnAhPKOvSX7T+3N5W/k3TgAI5pFaJgYYBOtSAL0dznVb3iVCtV" +
            "1Hj0kxS3T7LRZjVJtmVA2ZR1L5IySnan2YTx9npIjtFHEhTS3FzJUnhKOp/GlKQv1Qr60gKdYaPscV9HgOjM4VNWW7cqOqwU4Y2K" +
            "47YDTRDoIMeainpykGBYC8uqqiorqoSdrWqt2ph26EB29iHqWy5EP0mnWucvPjiSqaJaFx/fGcl1uiRDQtj6zl9JEqXrJJ977jkL" +
            "fSR5fQiTyz5IEhcEEElnH58Z77wrq2QknT4qmx31kExP2pmKR5CMY007qwSUZWGgU052FjiWFZY1tNdHpR8gkgcePMmD0u2+8Uxo" +
            "aYS4IW27muTqdbz0qiIZopzVUp03T5s3T0XyzdemiGKdSD/o7GP8+LFjx/KROXtbdhWLNQt4RrB6wB8tLdA9WjzzjLlaKRlLPAbD" +
            "IxTqEcFLhPALI4YNs3f2nBHwLiMZJZ8iK6s5Kowsg4yNw4CVOLJABx1kzhkMWMubiGNDRcGZyrqm9vrN+3IO4LhdYX4Bd5N4FlJe" +
            "WdHvsYeSJGe5mt13x3ZlKYZ8OEnd4gCQnKkg+aY2SX6exS8VYCQd1CSHqEhqixT02AqSmFj26W2IX4E/xgnnXt8Dkqy6GrUtOlpR" +
            "0KEbxrVA7kuP3XYBA50myDwqy1mg01xxqIAcJCWUrc1VhYUVNTVVDW31m9OphSdHRfLC+coLpg81yXXMuq7lZZ4ukfTtAknpVPJX" +
            "k3zeVtyRxUmawVeGjRgx0RtJMoUE74hL3neKeJVfS52gBLkvM2FbMVXmsMZaRoFOc1Nl5iEAV1OJdhaLdiWHy4FjZV1zc1lI+oH9" +
            "OdnaJC9Ulj9Qkrs5SvVyJc5xrUwynC5/UZAMkJbVKTG+9dZM3HLm6ztdx7qip5xMJMeBdxzL7ryWjCuRHD7Smh7wujmSHDJgAMDr" +
            "b/6HP+jqpI3tGEYSsko8IWHnIjYTPWWSgDJ6m8JD6sY5mZlJO4vxCLKhCTJIFug0N1VlpJYBuIqaNu4gs0swoaxqbW+rOzQLOySB" +
            "JJ0zI0cgWQ4kz5saPDiSuwXJnbok12uTFIN3KpLaSaUvu6JRRVKgdCOSk8eNGzd6DNhWdqrFVJJIWvNWAQXJwZ2RtFGQtOjTGzJK" +
            "fNKJbtpbHbVRFFiVZ8hJihoddZLvi0WOrQ0N6CDrWEWnJiueHGSlSCgLijGhJLPbVl+AJCEJOYyuknIQ1pF1/0n2R5LAsmOSW7fK" +
            "JHm/ZNdI+np7c5LzZnoJklQckEiOnzx5PE0Q4G2CL0ACOQIjF1tbO1q/aqfQSVqSy0gOeEoPSfSUtqzebom1HqyYw5fsnJ39Qt5Z" +
            "LU8+JiUoCwEqkJlJsfubfqZAp6Gugo6SQQELYvJRAc+TnW0DB3mmooYVBn7Gk+by1fswdgWNzKG2Zer9QJ28YPxgSKbuVZFkNR5+" +
            "QLlVtq4b5DsK9JP09/WV2tDneHvPkUmKAxG28gPNKydJKMeOhTxkJF6CNHIMI2lrx4t1lkMZSYvOSVrb2tjag2m2sRmqJOnkHhAa" +
            "yno7yK4m8XiVOUgFSXCQmfXtPzMHWVFJAWtzU9muDOTIKgFtrfUlxeAvK8/XsE/b2trqt+47kMNIFp45c5aHrg+CpKmK5O5ddKq1" +
            "a5fWyrNI4MhJ8h12bPsyJymtWpZ8pd982rMsSM6b7iXsq3CV1JJFnR9gYOks5IUX7IaNwLs7SRVZqQ7BjBgxlHTS/Ck50MESuarS" +
            "wy7gscWTsBE21gPBU9LKORs8AtkotiDFKs6slAqZhHY1va79ZyqxNlVWtP4MhrWtuTI1pQwMa1klOMh2TCgL8NPyylb2aUVBQ3vz" +
            "vn2HWDMWHk+eZaeTZRUPgmSaiiQFPdok0VEqOLJthIzkMt7/oU2SxiiVJKf73ovk+PEv2Q0bxm5hlUlaW+OmcpkkR8jXA2ollYwk" +
            "thpY8OWBQDIEdz7Gqht0tEus+xISIIEEY9ra2lxX1fwzVQLqMuJKINC5wI+WG8oKS6pAIS/wk+aKwrK6tp/bCvcXsnAHx2AZyQtI" +
            "8r77yc5IbonWKfIoSa6iVegdkfSeM9/HZ76viHmmz+uI5MsTBMkXXhgxDK8mG2MP8KytrRlJa8hChgwZ9DRWzfv3vwdJfjht+0cl" +
            "ySh5iJWTVGFMS4fEow2cXitIQ00T41ifv7O4Sjpabm6qSC+urAND20QJZVNV4eGKuvrW9uY01Eg1yfIHQzJVjnjiOcmdsaSReG06" +
            "W7u8foOMcv169JWCJB/BUJCcL5Xq5gNVWn6O4qsgKZrrJkx2wwbJCTQwieWel+iY+YWR0u0PLHi1tBw6dNAgCEmBpERRRmlhoSz1" +
            "2NmwpJKWI3GdVE4j61ZYE6IO4AEV9lc11RNHIFUWnVWFzcn1PGDNOoiVgApeGKg7k1NWWVHV3NqQmphDjR85RJI3f1yoOF9Z9oB0" +
            "snOSkb+KJO6t00uSR69TtUm+wElKKLVJSj6SS9++XSIZ1QnJ9KTNCRjotIE+Ntc3YMAKDvJCTEpFXQ1PKFubKrMS0c5WYkKJhfSz" +
            "6SWVEL42N52J3JB94CEh2S8jQyIJ9pVZ153aJNcqzSs2pEs3weCOx5DQZXpITgOU82WSkp+c/qZMEt3kyy8zknSyRSRH2CtJWkok" +
            "//AHClplkrRdTmVfbXjrjyU9D085eYZu3qZaD6AmuS22pp3pY3MDckPDWhMfX44ceSJSV5B4phJnB1qZfpZlFpSfL69qbi6LDgjd" +
            "x5uxaINLsdSPdf6BZSF7QVJlkozltmgiuV2lk0hypeJOH1JLvAhd7Sff8vGdM8d/oe88HvR4vSm0UqGT3FESSTCuo0eP5h0gomA3" +
            "bBjVBAY+a2UlqaS5zNFEoDSXPCVTS+q3Qzdp5+weEqW16kF5ArmzigJW4tj2v6SQDVnbz9bV1VRcIHBtTSWJBXS0zBPKmoKCsoqy" +
            "iqbmqoSlAZsJ5AFcIoldPMXsdJJInn8ISW75LUjiLslfQ9LaGklC3KMk2RcESfbpnKQl3kHSMcn0bdsqKGAlB9lGDrK9uSSyoK6+" +
            "jgc6kIikHQR9rCyXEkrkCIa1Pn2Vf2jSPjVJfs5cVvGASB7slOR2PSSVF23hQL+S5HwfXz9awuqLqwYWCZJ4YYg2SYx57k3SGkiq" +
            "zpef6kvNq2hb+5jIYY9EkgwyOEq868ne2T1UsX9FRXLzGQxYASNwbGYc2y7sPFTXAAqJvR3YIpCRWlaHGWTb/4qEsrKsrK65Pid0" +
            "Rkhs+n4auDt8IFsOXUkjKzB2Nb7vflJEPHv3IkleQdfKJzeo05C1ijt9li2li9IClyxdoq6i49KI+QvmSSKKrxi7TuGJyAQ3mgmZ" +
            "IJEc+QKJreLSZKy+PfPMM6B1gwZR7MpImvZ78klFEEue8vnnnx9mJ0iaI0knd8/Qbap4RyKZ1oocFQFre1tNTGoNHmXVsBaBmqyU" +
            "Uqy4YqEA2+sqi0uqqsrQQW6dGRCVtj8dQGbSkRb5SazVnWUq+Z9N8p2Ae5D06jpJCnWGDrURJJlokexvrk3SRtjWe5Pct62ZOELG" +
            "39TOHWTqzirsaq1jvR01OVsKMNBhrVh0tHyhsqyyqbkmbbXv6qTMfemC5CE6B3nISLJpLR2SkR2TXMGqdUDynUBdkgvnz5dQ+ooO" +
            "Zq/OSYp9yTJJSxVJ5iv7AUlzZWIJJG2piC7Frnj7rLPPxm0qy8r3kyUUYqDT1tosODZlbD+PpfO6NopQG86sT6uExONCw88sETl4" +
            "oAQyfnCQxTuXLUvIxIUf+zL3M5L5BYeLQSfPsIMQJFlx+fwDqrumIUe5d1n7qgktkuEKkmFhRHJp4FJeR1eR9J8jk5w3801RRBfn" +
            "zRNo4m78+HFjxgDJMfYjiSS/kH4oN6/YeT5kiDZJs364qJzk96Cd/bEBC5yqvT3BtMFvesba2oZIJuiMmKfHlmEBXHBsbz4Wcbap" +
            "uaGhjldcKyJiztVUXSznLTz1xZnoAeuam8oS31sWmwkgEeX+A2zcriDnsCKdLEdHefnCw0FSWrscdW+S7y9lJPmdTNId2To6iX0g" +
            "jKQ42lKQHE2FVxXJETJJK6vBQ7RJmukl6eCgJunks3qbnl0BSbEVyJEHrK3nwgsasKuVOcy2utTtpTU1lWW8hQd7lcvKSqqamsrS" +
            "ogK2pgNEppIHOElwkoelXTwPA0nqXOajsDu7QHLVKpkkXnoXIO4H+eUkWelVSZLf2CpIWpFODhqkU+dhJFkhgNVqsWHyeWqStOiQ" +
            "ZHpsJRjXn2mata0yOq2+uVkEPm0N6RvO1tRdLmctPKCfBwqBY0VTU0Vq1MbNSaiP+1Er99M4iKgLaJM8b/KASKZSDT2FJmHjIA3Z" +
            "tW2bIBmp4yc3KEiiBC6hS+9CFilIetPGs4XUhs5Jer32mookr6GzBjsiSeGO3QiFTo4Y8fzzlpaDBw8eaGFOWqlDsh95SbzMDG9Q" +
            "BpQOY8YgyactrC1tbZz8NqobBURNoAL1ERWyIT61rvXHpgZWqWtvzo/Ir8FhngbWilWZnc0yyJrDW5cuiz1wAJVxXybJgf1xCftz" +
            "DhdwkIIkRTzlD5DkXpq8k9a4KPdJapPcsJ5Iiuso2d2F8omIUEmSeTN95bMt3gAypTOSL2iTHGJtgTMET+kj2a8fI/nk74Hk0D8+" +
            "b21rYz9mNJJ80gKoDpukl2RSelTV/5JC/ngs5bKCY2t5RD4klJcvskCnuSo9tQQ41jTXl8SG+kUl7UtPQ5LAMDMzOyftQHN7SSbj" +
            "WPgfTXJ5mKSTKpLYOPCbkhxIzee/jOTTSHLs6wGb9ZHct60GuzdaS+Mqmlsh0kEFhYTy8o7dlxvq6yrriWtrXUHMsQpwkM1NFZlR" +
            "IRuTMlmzD2rk/szD+w7gQUlNOq+5qklWPWwkt3aJ5IolS1QsMXyVSC6Y6dUpSd4qOd7+pQnjOyA58LnnBnaZJO2YsER7O9DW1sk9" +
            "YLOe7Ujp+xIqQSEr4s+1gkLywKetIW7HeQhfa+oYx6YzMRnny0vQsBYmrMYdH+lcIGo9nJmOpb6fJZ2ku3tYAR2zkAdAUjrVSt37" +
            "AfOTsXHKmGe7bsSDnSDKS5vRvLKb00NCZjGtnONL1TpaDuorjpvnTWd1Hq8posFuKnCczDrsaKYAw86RrDJga4swR9ra0iSB5cDB" +
            "Awc+Z6HnZEs6pnz6aYshls/R7KWtLeWTzzo4OL6uJsmcJMCIrWhvOFjWjAllKwtgmw5GljY01NfUtLGTrfMxqWUVJSV1YFiTNi+l" +
            "DFIimbkvoaQVvWh7W85+JUkpn3yQOvmLSa7QS5JnIjLJeYoyD6/YTX2tE5J2WiQt9ZKkGrqKJOikFklrB0dHtU5K/ZDpCWXnS5uA" +
            "YzPn2Hp2TXEDzp+zCmxrTUp8aWVZWVVzfdmBrQFRLO1gHJP2749Lb8CpkYam9ub0Aw8NyXw1yd3squZfS9IvYEkAu28CFFOQnD5d" +
            "TVI+ovzVJOVbBc3kPrshlnjQjPYVSJpZ2I5zdFWRZCMgACNtXxLqYytxRHDn1x9saG7irR+QUKZFn6msOIcO8sA2PyzN7aeqDjOt" +
            "CbE4HtvU1FBf396UeoBxLFSRrKx5kCRTU6RynSC5VX+Nh6WU0kXqSHLpUkZS5JQz35rpzZWS4RMkWbekfB7CU8px42ndmb1EcuRw" +
            "8pIjrZl1tYSQ5xlWtENoT5r06atF8qmBA60tRScXkHzK0nqso7M+nUxDnazEPjpe4bkckVjX3NRULxKR4vCMisoSPIM8nLDMLwF8" +
            "Iu6mA8G6TtrWM82oj+hRm9vqk7BQx2LXEolkZWXNA6jWdUZyS2ckwzsn+RYnOV8fyTdVJLFtAG8lGOcgkxxhRdW6EbQtgpG0UJHU" +
            "tq1PPYUrJWxlktbW9tokE6Ruc1Cr1naWiDRnxFQ2N7NEBPWzYntKRVUpnkGeSdo4axspYyYjCY93HawHn1pXX1dzubn959aahMOF" +
            "ekle+E8huaEDkn6zlnGSMwKYeV3A6q3MvnZM8k9jxoweI0jaKUlC1KpDUgp5QDU5Sfo2bJTkJAdaIEnPkCh1DsLyiPRtF7g+thZv" +
            "Oa/g2FYXF1dWVVZW19pUkh4bEpWeSb+BkTx0ICENODbX1dXVXKijI5KKqP2C5Fl2PInnkw+W5N5fZF31kKSs0j+ALXXxmznD39+7" +
            "Y5JThUzmh83jkeQYTnKMtfWIoQqS1tZ/1CXZD6IeUyDZXyI5ZOgIa30k5TV02BMJYJL2RVUycOcji5sQJK/A1qfvLKmpKAUdrToc" +
            "G7IqLZO7Rswg9x/Yl14F6OuxNwSbmSEJaapEkgVEkucgD46kKp/cLa2u27VzGxbsOuh4pVtiFSFPKA95liwJ4Lczs5tFiaSUhdBY" +
            "rNSZBRhxyvnlCdS8jKuz2ZEWkhzOvKTNiKFoXIHk008zknR8xUia4imlqalZ//7UqPXUU09ZDIHf4kBNspykqxeSpIZz2boCyaSo" +
            "CkwG6+LzG1ohdOEtA82FW0rqa6hJpzBhYyg4yH1c8PAqPams7ef2pvr6uot8qhKkfmd6YWH+seJiaeIOCwMPWCclkrsFSfkCdcVY" +
            "c/gvJblg0b1IYswDJMe+JEi++OKLoFgjR9hwP6kiKaSvSU8g+dRTnOTAgU9ZPjfMzm6s8JPmA+0cXL3f35aQyElKs66gk3hBRNPe" +
            "rIbWVs4RwJSG5dfXV1Y0gWHdF+W/jZ9BMpqHD6TjCvvm+vr6y+d5b0hdwfn2pp1pBTn57BomUkkE+dDopExy6y8iSSgDFvnNx1Ug" +
            "/mxcS5ekGNvy0iU5/qWX7Ink6NEQs9IcAVNK62f1kEQvqSJp/pyapAWSDN0mrTCTSe7DiKc8tQ4LA+KouTI8rqapprKprbni8M6Q" +
            "bfu4PrKAJzNpP20EhYD1QiU/sywtqGxob0pIy1GRpHjnwcSuKpKMZRxV7KK3KWcoN+hYVwnl8rAVK5cGcpYYvi5YACjFKeWCBQvk" +
            "Yp1ivPk1RnIq27vM7OtLL41nRZ7R7EwLjOxQQmk1FByl0k8qSj1A0nzQIPSjf/zj87SUCXJRJPlHW25dRbtAAhtbRkkqvVjTCnmI" +
            "4Fi/e0tFU31VfVtbTXHSxo3ph/fxAiuRTIitpEpAQ/3ly6Kp50w52Nn25p37CnMKeNG1tIR7SSBZ3vsBkUxL65zkhq6SxCF1RpKu" +
            "bJVqPAv0keS9kvpI0vmkIGllNZTv/lCzpBREJkmbeokk00l70ElGUmwX5BWefZlJlW1y6wfk9+GlTQ2XgWN9SXrURlwPSfehs8Or" +
            "JJxXpwyyppLt/WiqKimrqceWn4atSpJlj0jem+SQrpC0tu2YZJKcTWKdpqa9VVRcfzw251hTU11dMyQVh7dtTMyGSGe/IHk4M3Z/" +
            "E86r0xkJd5AlZ6vqgGNzW/OFjftyOiLZrdv9XORiLJNkd4YQyl2743dpbzxTcWS3/QqWy4Hk0qXcui4JWPj224tE0IOlAex1nTmP" +
            "Ol/5DmYlSXb9JCM57qXxIugZOdKWqnVA0fpZyjBo25kFj10VJFGQJJ4029qPHMNJmplbEsmt3LLyBYNkXZP2xVa1iUrdueWp9c11" +
            "Nc3trVXFSVHbgF1mJivoIMgk2iQJgU6NNOZcVlABGWVlE+7IKtkIOpnPSEqlugdMMlUiGR8vSO6M3tLBsRZbYSeHPCGhS6WYB0ku" +
            "5Ff9UvCqJDlTh+QEBcnxEsnRo21thw/HjMJqOCYibD/WQHP9Mqi/OdNJh9Fj1DoZujVB1ebKCgN4qsUMa92W+Jrmhpqm9rY6iaNE" +
            "8kA6bZJsqGvgmUdba9OF4rKaurrL7OirqQxJ8q0fpWUiB6msrDtHJLs9CJJseV1XSUaEq4PXFV0j6fWm7y8mOXz4s0DymWcsOyU5" +
            "oAOSa6P1koytYhvpM3ZfboXUAhzkmfTV4CAZyExWmkvaWQIZZPPXEOiUs/G75qr8kqq6upoaGhr5+efmis37qNtVh2TZfSeZRtME" +
            "TCs5yTgs8+zaJdbab1eSpDUDjGSYiuQK/0AuSwLfZubVj3XzzF8wTyIJbtOL5yFenCS73ReL6OPGj3vp5ZfsZZK2L744csRQImmp" +
            "j2R/0WsHH/8AWmutJGlOJOes3pqYoLVyB4PShCpsGTiXUkkdA+3NJWmRqxIER7pr4MC+2GzMIDHzOM82u7Y2lBy8ABwrxdBITVtN" +
            "VBa/aLtE3BTyoCKeX0lSK58UJ1tML4Hk2/pJ0lSBl1QZ0CHJryhAklgbGP0iRDyMJO7+6ITkH5CkpS5JrAxICpmqIFn5c/vljEos" +
            "DLS2t1Zkx66OzZSEQCbgXGUbcKyvpLEtHAs5BIa1ppLWu7Q115WV1bfVR+UUF/IKD9v7UcZInrvfJI3ZTHOHJKMZSZV/DJeQhv0K" +
            "knPmTe+U5EsKkli0G24FJNkWl85JDuyQZJJEkjfi7AedbD57ARLKJsgvaooTw7emHZBAZmUeOLwvoQIyyIaGpoYa3mXXVJF1pqqu" +
            "5uJFllDWl5ZU1Te1N2zLob2u0uEkLw08PCRxYktBcvPatZtVJNetW6dlXwNllIuAJCvzeHt7g5+chx0gvoKkl4Kkm5sWyXGC5MgX" +
            "sSUHSI4knbQYQit6dUj2FySf0UfS0dV7tYJkWpLUUpVeUd+MA7CQS5ZlRm1MkDofkWTOfiqxNtc3NNVd4BtB645hxCo22jdXnqmo" +
            "g4AWdDL7ISHZW4skXl0IWYiiDV2QjGBr7TlNJKllXlkegunH0kXMU+L1BCzmWbBAmm6eN/M1sSJ0CmDkJEXIM45Z15GjcX2ErcOL" +
            "WEUfbgXBK5CENOQPuiSxVNd/0DP6SNq6us7fGJsIBBWLsBhJiEnbkGNr1ZmEzdikI9vWwwdSS5rBiaKDrKjiHIuzLoBhZYt4IO4p" +
            "LoH4tQb31m3MRut6lkhykBU8dr2/YoJ+8qCCJBUHdEhGiqsmGEmmnVokQ0P9OyA5f54+kl4QvrpNBq3snKTtcCoO/BqSYF3nb45V" +
            "hTvpkp9sA45t9WXZsQmZSjl8OGlfA18Jyh1kc0NJ2tma+pqLlbQhpLnmzJlK4FjV3N7eULgRL50ElTx7hutk+YMjmdE1klGC5Hok" +
            "GRERcW+SIg/pjOTkLpLEaYIOSZr/YpJJ4AbbGyoKk5Iys/eLrIM4plfxTVmXaaUZBK/nUgtwgQuv1NWXFlzAwgB9sal4LW45exhI" +
            "/i7toFwbkMp1u6QrmaLF1Voi7Fm/PjycLZCQd/YyP0kkly5ltxiylNKf3w9LJGcqml45SlWVh8Ec/9IwO4fRWK0biet42HnI0KEQ" +
            "u+JxyB/EfgiJJDnKpwfhFwcNteQkR/4R1zCBdfXwV5BM4xEPTuiAI2yqLNmXsO/A/myFQu5PutCG0U1Tc935Gr74Iy2toq6GutJx" +
            "Gq+s4DxyrGFH083lUYVnipl15SAhDamqegAkeWVAUeW5B0laW0ePqWCnCHr0kYTw1Q9Jzlvwpj6SXiqSeLmvfpIjRuAI5ZCBFs8M" +
            "ZKJFsj/VXbVIWljqkmSrBqksXlZ2IAnHrniZ/DDo4+GkM9TF2tzcwDbXtTXXZCSW1FRdvlgnFipB/FpXd5kWL7eBea5LkEjyLARb" +
            "JC9X3X+SpiqSfMhHcXVhtPb1BDTbI5MM1yIZGMKOm/WR9NUhOV2L5OiOSdIxpcVAFUlWE8ClhIPBh1oPkUiCdZVJai3gSWfDAPv2" +
            "AUcEuX8fM6vAMaeJBtbxgslW1Lgf67K246KsCp551BVj/FpzuYFhrSmpb2/OyinWIVn5YEhmCZZiKU9KfJyCZFTUlkhcBE9+UgQ7" +
            "G/hmexAlSQxeWdFuAXjKBQuwGX3O2/PmzZ/jv3Ce70xpEYjkJ6dITVmc5OjR414aZu/oMGY02680cjQJ7R2wsbYaPHjoEPCWgweA" +
            "MHUcoBnQ/8n+5oMJ5YihI23ZlTGW1DVp6+Thuzo2NVVFkhtSlnYw70gc02kFIW7mqUePiIa1NCYDHORFfsVEU1l2WU3d5YtVbGFv" +
            "XUlZTXN72xnSyTMKkpWVVZcrH4xOyiRTdEmiRnZKMkyLJKFcqE1yvi5JURxQkBwD5pWR/O/Ro8eOGTl2zD1JDhg4oL/FQEZy6HAt" +
            "ko5IMlE/yX2Z+0ScAyQxBGKbspr45rrmyvj4C6CA5bThDD4tgMyjRroBpqygrA5S0oZDxcVKkuAmHxjJ/INqktiRdS+S4uI7raBn" +
            "BSe5JNBfJjnTdwGuCFWSlFmqSLKQB60rkPzv/x7nMJq0dPTo4ez2UGsrPKdEkoMHyySxOX2IIGntwEham5s9NRAiWQ9fyCcT9ZEk" +
            "mozkAeBYAgkG23jG57TqM3DB0mXq9aCenQLMPC7yvTw1JSUVl6vq2+pS01mxTtUiebnmcl35/Y94gOTBg4r7X/hme5GGRCn9pIh6" +
            "ABrApOvvZJKhS0OJJCklJ+nn5zfz7bfnzZk//+2ZOiTf5NffTeAoqc4zbuxLNOPMBaAOR6HrJoYM5YslkSROOA+yeJoqPwMH0Wj6" +
            "8OHoJe3tbW2HPmlGNR4kqVpwlq4oAWQyhTyQmVZIKwhb27CazuZ7zu04AxnkBZ5Q1pdklNfV16Fh/ZlugMmpqKqoaW6uTImlSYLC" +
            "M2f5NUzlD4zk79I6IBn/y0mGcpJLu0bSSz9JrL3qIWlLJAfSTZS6JKknVpukJZCc2QlJnkImMAeJCsnbXlsrd2fU1NdVcgfZUJ5O" +
            "JZ3LPKEsyS6BPKMJ1HZDZPZDQ9JYJskjHqRI6wYYya3IkjCKmLUjkqzDDkBi+KogOXPmgvn6SULEQyjdFCSVVYJxCAZcpSAJaeVz" +
            "zz3HSfbvjOQfn/69ucXz9o6uniqS6SIHod4OJHk4KbZMcOTdIG31qTEXcVEWP/OoSM2ulI6yWpvLswrKKivqW5tLY9ZGU6kOrWsp" +
            "G4IlkperLl+uO38fSOINYp2Q3M3vhkVPKZqXI1npda3IQlauXEEUyVFqV9FxDciSAP+FixYtXLjQzw80D0Ke+Qt8wVEuUFlXLy++" +
            "9EwmOV5Z7wFf+d9jKOYBkiOB01CyrkOHDFbo5JAhg4dYCpIU79iTn3zqyactHBxdFdY1LY26linOOXDgQBa8z06PLmilFYRtzU2i" +
            "fblg/dl6vigLQ9R8MKygjzzuqTuDi+sqm5qrsmJ2ptP9dsV8RW9JWQmruhLJ8t6P3WeSGb+G5CpGcrVeksCStjAvAq1c4OfnBTq5" +
            "YA52ZM18e4FWxKNFUhX5MJIsdiUDOxwnRbRJDhoy1GoQ1QsgHBpu6wgg8Z4K66eeMlORTMcxAjXJAwcy49KbaGd2W6vU9lqx41h9" +
            "Uz1vCmhtOJOCEWsluyqktb40p6yyvKK+ueZg3M7EgkJa68qrdaUSyaoHQrJ3WoFEkuZ8OiTJfSXfxBOul6TQSiXJmZzkggVv34Ok" +
            "Gx5zUaFAD8mRw2nCAEDSpbBdIWnpQBEPXbicxEjStgcuOUnkIGl1HZ/vaW/YjZvr6i9TQtnWdC7lYFVdHc882prKs89UVV7APVlb" +
            "I3dlFhfy7S2MpDxJ8NCQRJScJO6TvCdJ7VPKpUqSC/2BJFrVjki6TRWOEi9v5iUfFvKMkUjaKknKVxc+PWjI4EFDZJLWZF3xFiAg" +
            "+eQgy1FO7khSrDvHmut+1hAACnkorYJzbG7gm3maDkZX4MazetZlXpWSUVFfd5lt0MbNroUVVZUQsZbFhUfGZefkK0mWAMmSc4zk" +
            "fbOuKjHam0/mVZpRZ5eoc5KK0bvICFUPyGqlKEli7LqULbnHoGeB/yKsneMJ5YK3Z85TkWTc3HDrgMyRSE6gJXajRT7JretIQRJ3" +
            "LGFt4GlQzyFWgwdZMpLDaQ4WlBKCI3OIeGztnJx9NsYmyST37TuwX5BMaxaGlc+FtJVvKWlqbqqrY4lI/aH4MswgxcKzkoLyqoqq" +
            "pta69M1hWzJzsrPyyUvyfaCl0toPRHn5AcSuXSC59d9KEkFOcXWbOn2qmuQYjHVAL+9FcsCQZ/WTfMrCWg9J5iNx8qqJOLY1C441" +
            "8QU4oC42152NKUAHWSlaeLLPsdXnJbHvbUwryMnOzgaSJcWs90MPyfvfM7D3mA5J0YiOC3sJpbzLRdmX1XWSby/omCQ5yqlKv4n3" +
            "h7yE9nXMaMpEJJJgXfliSUZywNODBw8cZP4ss66DbYkkpC0OSPIPT5kPtHnZA0kCQWZbWbxDJPcV0x08rc1iLiR1bx2EPWxlbxuk" +
            "/BnA8bK41Lcyv/hi5YWq5uby1MiIuBzkiCTP5JRUyLFrWVnZeSJZ9UBIGqUey0dhnjJViRIcpsrA0kWcm7E8ADzX0VnIBkoqw0ND" +
            "QxlGEb3SWCyklIuAH5KkB3hEyUZi5RvTpk5hcz6s5jOdNBKLA/bUJzl6nEBJza/DrYYPtySdxAPKAYMHD6Ii3ZChg5+3HjjQghba" +
            "I8kxtrbP0T57e/dpszYn8ANm3Nohk0y60AYcfxSrJPNjsM1O3E1Qlxpzob7+8sV63kRXcKyiqhw3u2ZuDo/OKjyUnX0oPye7sHB/" +
            "1c8/VxWcIZKlELueYyQvV9XU1JU+IJI85gGMnZIE1WRlgnXr6Nq7Dkku+DUkp6tIjv73ksSNEW18cPJc5HnalMU4Nh3bXionlK31" +
            "xVllVRfKIWI9tj1wXVZxNt6iVVBQkJ9WDJ725/qch4skZ5makirUkg1Sxip2ZWHr63bpuHLdOhylVJOU0xBdkuxKUb45Qr63ecqb" +
            "HCH74DZZkBz934IksbS1trZVkcSkUpAcaonjBuxqLQdHByKJdxPYuU+bsTEhKZUSEHyXzknu3499PD+zjRGV24spESEH2d5aujwD" +
            "V6FfphPK1obS9JKqyvKa5qay2EV+CYWokEiyOCutqr29rb29rLDkjCBZXk4V9KoHQxL8ZP7Bo/n5R48eVRlYdJTx8bHSYp6tyvlm" +
            "uQMWe+xWr35/BaQixDNQKg6EBHCUb8/kh8y+Xl5vTmf7ebw4y9dee3Pq9Dc8hEpC/jFhMrtja8wY7CAY96KDIwU9ttZAC2Ie2tpL" +
            "mSTe0IRNWgOHDBqC5fOBlta4VmkMVessBUlJJwFkGgU9eGl9ZmZcxc9i80dqvbwpq61uS2Il7mdpYlNZ51MKKirLLja3VmWuXbT1" +
            "cHFOfj6Y1oKCwv1lze1tDfDrbE7J2bO8xnMOq3U8n3wgJBnHo/kZyqiHVizdmyQ7qXx/RTiQXLo0VCK5aFFI4NK3KeZZ9LbcLiBI" +
            "TldMqatITuAksYwOb38CkqMlknRXGlbQBwDJoRZPM5JPPz2QlhEMJJKjx9jb6SNJV2lLJLPYXMjPrWfTarDiKip1GZEXcOMZSyib" +
            "aw5mnGN3ShTHhryXWpiTjSSzCgoOFtMgXl1TW9OhfCJZymfTiWTlAyGZwa0riKrvNT4lMY5OKulqJuUmEH4qwlnSkfP7K9C8Llsm" +
            "F+x0SC7oiOTcufPnSG7SjZGcMJ4fiPy3RBLbmEeOVJK0/KOKJIhE0pr11mmRZMGrIAkc2z7ZfRHPlpv4StDS9WcaaBU6M6wF8Wch" +
            "87gMhjVtY0hs9mE0q/n5WTnpGZVt2LX1dU1za32qQic5ycqqmgdA8omMM8eOKUmSgU0RDZOJu+Njd8XskpdLKgs+CpJhoaFhKJKv" +
            "XLR0qSCp6KuTN4QCSXSbuEILPpvLObpheQeb0R0n0DWjQJKV0EfbjrTGXMR66B//aDVkyGBRqiMZOoSTxJHmF+zt7MT85EvT5iDJ" +
            "tNQ0CSXkk1kgmXE4F5Jaqtxpf3EHJJQNDTU8ETmXcvBiRSlErJWHYkOjssFBUvaRfzC1uJntOmtub/+xJo5HPKxvmZ1qEcknHgzJ" +
            "o4oAVk4rqZ5OJGO1SWIbgXJWZEWYYk6EH1NKJH2FeZ0nPWANWXxLDyPpJuIdIDkZoI6b7DaOV+sgoxzJUkrwk1ZWkEUSSQtSUH65" +
            "uiUn+YJM0mnanAAkmSSj5CSzkiqbz5bSKkmxiSd+b10zGkzmL2vS0sqrytGwliS9H5ZeiOEqkDycnZpW04Yn0nXsNsPKndk6JKla" +
            "V/pEt/ttXYHksWNH8xVZZboKZWI8khRaKUiuw4aQSBklnVjKjXYc5SJGEuwrAhSl1+m8NCCvmZyP69KpCgsksTIwZpwovvJ63egX" +
            "Rv73i8PxYGvos89ikzKooiWSJMGbCxhJx/Ej7Z3syU8SyZDNCVLRlRVeD2BWn5NZUd+EhQFecW1O3y5tPMNC+qHU0qoKiFgbStK3" +
            "vZeQU5xDJAtyMtPLWnEFCFlg+NbWyzvpiBLCV07yAlYGMHbt9Xh3kAdEUqmUqXgDLpGMi9m5Mw4vwMPhWCVJPhOL7ejha9asCWeH" +
            "ziKE7YwkqwNIOwioz4eRdHMEklirm6BLkk62rKyIpDWaVUFyiJIkLrTnJB09tEnuEyTTIZ/kqyQhmTgXeRY4NjWwS9JaS3YVVFWe" +
            "r2pqrsjaFrI1q7CALgstKMxJI8NaX3+ZDVC2trbVx3GSrI2n/IJM8r7rJIIkTwnRq9QHInWCoK+M2xkXtzsxMS4uEdUSSW7H2oCq" +
            "esesK/BU9mYtXcTMKw4X+M6bQx4TkfI6HcGVjC1/1tVVavxQkRQ1O0AJ1tUaSFoMsmQkh1DfgMXQZzHicXKyH2k73JIufhnlOic0" +
            "KkGlkXi8nJWVnZNW2S4qde11MceacFMWT0QqYzIqaypwUdahhKjN6YXZ2QV0x33hgaz6NohYWWiL96jnVLU3xWZT5zJfxlNecUGy" +
            "rvfdTx7jgmqZJfXZZaTS+F1MTAx2g8TE7NiyIXLL9u0ROGu3Ojx8A3DcQm+RrOEujEgiSxb3BAauWCaRJKHWD4nk9LnT57KnBUh4" +
            "1s1t6nQ3R7CuY+V1IAqSMkvIOQZbDaGmHnSYAPbZgRYjre3sZJKQhdhA7LpUTZLOQRjJNr5KsiklpR7cJefY3pAaU17HDiGTtq5N" +
            "KoSINfsQ3pyVk1UBEStwvMy60+tLSmqaGEmp7soKAw+GZA8FyaNHs+R2yfgPPjhy9MSJk5dQqi9dOgmCD0+ePHFkz45Na5YHvr9x" +
            "w+ZIWvASjvZVkFyzZvkKvNoHi+kdkgQfOXeOmuRcIjmVSI7rnCRlj4MH8/asQYOGMJK2v4BkKq8MtH20owJPKJvb+UKXiLN1VWV4" +
            "CJkZu3Ln4cOHyRYXFBZmldBW1/oqvjiivOB8fV19e3NsTkkxnk5iYYCGQqiA/gBI9pJIFhzLhzewrB/sPXr0BNCrrf2mkaQW5Jtv" +
            "ar+hj7X0aW31ySIAGhMBCrpuQ6R0PrKGhB6KuId5xwXKu9KmT507d+68+fMWE2CeTU5lRyETXmb9ddibpUMSWJJG0oLJgQMhJcEe" +
            "gkHkLEcMH2ln72Dn4GT/woiRI8yfsgDrOslzaVRcQmKSkiRwBEmsJIWs+aC0WbHx7PyO/Lr6i5XNrTXZCZu3ZBLG7OzDBcUHcupo" +
            "J09NAxv7qTpTWlNXV9nQXh8lVeuYTlKJB7KQsz3uM8luGWcFymMYuh498fElAMUJVlefPl10/HiuLMeLTp48XQ2Ur16trS3acwIU" +
            "dNOasNWbN0SiYgLE9UiS7C3WCrBlcuGCRYykyDmmz0WhWoEgCZ/S6rPpbowk5CHY1qOLEnWSJY/PPmvN/KRM0sbWwd7R0f6FkSOt" +
            "cS6EkYyVSNKaViKZdSgV7yZoyDjGEhG+2hUvLaypaGhtKkmK2px6mIMEN0kRKyhkHd1D2VxTfKYSd/U2t/9YvjmHgyw9V8Z1EpSy" +
            "pv7BkcSQ5+NLn35Deni1thoI5gYHBwcFB+Eb/eISjAJIgeel08C0+tKJIzHrA1dGRADF9SDh5DkpJQntkOS8OQvnvS2RhGeB5FxG" +
            "cgzyQ5JunZFkIpEcwUiORZIjRnRAcr8gmZNU8XPb0ZiGtrYfpbsJ8iMqmhouN7S2VmRuWxWXLTjmZKcXNwG+pvqaZt6WVVBOXZO0" +
            "WWn1IQXJMmFdHwTJVCJ5FClyTaw+jQw5PaTG8QmIwcHSJ7knq8nW1l66dGLPmuWglpvWY1YSsZmVCwTJBYKk7xxfLyIJDOfD874L" +
            "5s2dO3s2PoM2F0lOfvXV2a+OHz9ZWvvqMEZN0nqIpUzyWSsrSEmeHTli5IvDRw4dPvIlJ6eX7EYOB5K/B5Lub4RsjJUcJZHMIpLZ" +
            "6eV1ByuxwtPMNiy1nYs429RUUwd5RU5c1E5hWMG0pqVXYW2uoU7cX3istK6u7uJltlnp7FqwrjgSwkhCFnKx8sHo5ON7PwKQHyso" +
            "JiuYSQhVouAZnJxbhKYW/CbCXBy4PgICXCKJWhmGyWXgwoULFH5y5rw5c+cyuAsW4JXqAHI6LvSdN3cqFdFnizm88WOB45/GiBYQ" +
            "lBdxrsBSkMROAXCbltbPDscVIbgebYST0yg7UFvzp57ELMQ7ZGNcoqIdKxNIQkKZdTC9rJ448gC2ZkdGQxNuqAfDGh2dXiBxzE4q" +
            "YbW5Ot7+SpPply8208rl9qbyrYVnipFkSQnp5IWKi5UU8dxfkt169TCIP/Hxp99wjGRPlaKfpGRxmSQnHz8NNvY0quaRTYvDIndE" +
            "RERtESOWq8OwoM7CVFaE9V2weG5g4OLFi7H8Op1I4l1q8+cDSS+AOPXVVye7uhJJmt9SGdgXkaSNjYSSkxwyFHskbWxsnh+lJhmw" +
            "EXsk6SSEDU4CSazWpeKthc1tPBFJjatrbqppamut2B+7LSm7QDKsadn1bcCxvo5PaJXjAOXlino2QFnZ0Fq1NR+ykLNIkg1PXrh4" +
            "+b6T7PZ4d4Nusy8xzwgYg3UxapEUzwcHu5gaGWk0LkHIESX3OGkmREEn89aE79iB93RH8O12y3EKDwXsLBpUBIok2enIHDCuc4kk" +
            "+MupXlMhznl1PCdJ4Sua2DFjFCStrW2tJZJUQn8WSNLEga3tiFFO9va2w60twE9aq0impaXjKAgjmQ0kRaWu9dj6C5CHNLW11RWm" +
            "7sRFWUIh09MqqBRQJUoBZ3A+hM35QNxztqy+re4hINkTUpBNl7g6ns4l5dIGqVLH2S5M4EuzX+1raGxi1MvYCmAmc5iolFeuwmvi" +
            "yJpoQClKQBT5LEcJXMhMKg1YLl4wB5efzVm8eO7cxYvRus55gx1RsniH3mEZdtzYsWMVWmmLwIay/b1AErPJoVZDhlraAEpsdrVz" +
            "cnKyG2H9hz88NdDW0XVawGYgmZbOr9/J5H4S80leGWg7v/5YM7jBNohe9iUkZOYcOMAWD2RnJhY3o4OsuUilgNaGkpLLELBe5HFP" +
            "2dmq+iYgeQhJonk9RytcLlTeV+vaoxfkrUbJ1Rzj8VxiEaxPK4OFPdUYGfXsaWjYzSXIytjY0NDQGMQIRCOzBMUEvWxsrE4O3BWz" +
            "Xcx34WI0lmGClV0YCKq4GIVILljMZQ5QRZIsXBVlAbfJ4hM1yeG0LxRlyBBGEnfByiRtrAcMeGqgtT2Q3AihaxptHUzPzBQks3LS" +
            "Kphh/To+o6mtmTaeZSbEphfkHDpEJLOzk9Lr2rDGyid7msqLK+sBJJ9MryiuqIMgqPViRH4xI1laUooBD1br7h/J7r27G/TLq6Yo" +
            "p/YkYMzVARmkMLDAUWPkErRptpFx9x6bjjzbC0GaGJuaGpsizCc0sznL4GTOsvbI9JUxMexKA/y1XkFSsCOS4pPF83iFgJMcN3qc" +
            "UjUVJMmKCpKW1jjgo0tyGCM5yr0jkodS8aS5/cejKfWgbM3t7fXFibFplHkcRpKH01MrWrErgC2pa4UUsgQzSEgoqWsyp6QOQNY1" +
            "NxwLy3mAJHv0NNDkVX/TCNpz5VRusn6FlAKaIBeXoGQXA5fkVzWmxi7wjS5PGBv3JZWUBDwmZxnMWVYn//f6uGi2q1lhZ8GuLl9O" +
            "TQVoVedOR8uKVCEtmf4GBK1TGEmIVkeOFFOU45mrVLC0taUbuYcOtaAx56FWw/EWgxdxzcRL48ePd6JZraeesn7pdZ+lSHJfurTi" +
            "Y38mgDxw4HBqZTsY1pRK6hhoby7LTEjIljOPzCS6cam+hjaA0KozVEhWqfux7kwOfnYZXgB1WaE5Z4qZo+R+UrKu//Zpgsd7GPRK" +
            "BnVEKwhmNVc/SJdeRs8qPs1Lzgvq1q27UR58pRuqJJA0lUCaGhoaWQm9ZDa2sfGky+SYXXgKxklGopkljHRSwmJXoZ9z54JGyiTH" +
            "0PKPMRTrjLEfM64DkiOGWj/77LPWQ561HjHMRpukZiCRjEpgHXVEMl2QzEmqaG/Yew6H7dra26oK05MUGeThpIP1ENE01LHG5eaG" +
            "s2kleG0PM6wNJfm4UfJyA7aP1Be8X3iWetBJJ8vuI8kevQy6BVUTR7Crubl5ucl6SeblFVkNCNJAeONCJYC8IJdNQUHwbcl5Lr0A" +
            "Xs/uhgNknTQyNn4C1ZWzPFXbiCY2WRMYtzN6azQdhEVu2ULlvOX6Sc5TkRw9WnS7jh498oWOSYrbRKxthg3T0UlOMilpn0QyTZA8" +
            "kFZZV9pMqyTb60vg+cOiNgehK56TgEJyw9pUkVZcBakHOwL5sabgLG6UvMxaDZoqogpLHgDJ7t16PWbgcpJxPA0Y85LRduZC4KpC" +
            "6aLRBOcdTw7OAxObHNwvKFmj2ZSctyevKI9BRgkyMuxvpLSwRkYuwQImxLFXr15tvPSs1Y6Y7dExWyLWR0IAtD0iggrsy5Hncslf" +
            "zluAAY8YJhinlNEvvjjaYfQYnTo63gkDdnXIUKnag1WBF8Y5OjrhTcEOw54zx+n0lzx9QkAnxXURFLzyibt9ePHgj2Afm0oOpqbj" +
            "FhciebjwQFpJK9bmavgkbM2hdEwhz/NB9ZLiyrqaSj6Gh4vvUgrOEsgSLZKl/16S3Q00RyTDmgd5hcZUA2mhKv9IdulmYGxq5JJ8" +
            "vOg4oss7Ehy8ZzZ8m6mGu85cUtK8F3vI9hXCH9Nez25yEWFs8PHaRkD5TbDR7B0x8N8OIIrVn/VYmmU4GcrAxXPfnKckKY+mq0mq" +
            "YI4EldQiOZKRdBznBCRtbThJ39BtgiRv4+HDk+lV7biCsLUiOy2VDCsnmVQAbhOyy5pm0sCGYykleB1aDZtorijG8a0KsQDkbHN7" +
            "88GCM/ef5OMGBsHcsJ4+frwoud+AAZqBg60G90MjKpMEw3rEuB+l/SBWprOTXVyST8DTR5KV35d7BD2mgqSpsVE3q2QhuRAaX238" +
            "qcjovzel4IF1zJbtO5Ak1mXXI0h0mYsDfyXJYR2TdO2E5D4B8sC+unbcVVa8Lz1TWFU0rJl17XgdSD1rXG66kHiopp4NbNEAZUkN" +
            "RLOVbcSx/ty5egiLCu4/ye6PG1gVCYXMg5+1ywCrwQMG4IDwYFNkKao4eUVFRbNNsYgzG5406G4A35ocbOwSZGT8oouSZZ6LscZI" +
            "IxQTPsLjYG5f8/Ig8gG1vHZJY7XpA+w82AWaicV1rMsSSqGWUv/Ha2+++ZpEcswY7jHHjB6jc+Q8kq7khsAVSdqi28QLZOE7keTk" +
            "yWRdzQbaTvD2D92akCYVBkAnxTxzeg1GrDnp4DUzGcjDhYczy2htXZNoXE5Nox08TXyH5DE8yuILQBrKz1Zin2RzRjE7C8H/yssu" +
            "sD6efyvJbkwhWQaZF4QUrQZzkgMGmBqB+cTIhalncrKV6YD+hhp4tEkTlAwO0qin8ROGhqZGTxi7yBX0orzkV436ySRNTQyJJDne" +
            "vFzwlo1Xr9WCJ/5gb/wHu+PRyO7YDr/IyJKJZSTn0lEIrpDwmiq3Ckj49JMEYQdcOFiJFVcb+xdHA8nJMklnL//3tybqJZlZ1lx3" +
            "Zn9m9iFW88nOKSxOL0TDiqtcsE2rteFYfAlkkJVSxIobeSh+BY4VBaWXa+qb2xoyMkp48wfpZLkin/z3kOzWw+BZUMhrjaiQYFmD" +
            "BwwfLDji7jDNgAH9NZoB/fr3NcJ8wsWg9xOgxQaA8vjJ5G7dgnOTNb2MjQzRRD9hJBvjXJfZQYbGRoKksWEQqSTGTFaglsnoLVu+" +
            "SXYJOrL3gw8+wIYghAmqKaFcvnwBI8kH1t1U1lUAlGJX2zEOtkiS6SGRtB0+3NpGTXIskoR8cjxEPNsS08C8pqWlqUhmZ2edKc48" +
            "kJOddejQIe4lwd62tfKLfdqay2LyaxpqKlnE2nQxH3dI1rCT5qaaYwUXKy82tLZWJm45xnTyfpEEDwmpx7WWa+gh8/AnPWCwFdpW" +
            "bFSjLXADBvTTDNAY9TD+nXEf0+Ci5CAIUYNcILhJDnYxNIbPioJBYeEzKwOjXljVEcnKydkGWLMjT2lklcciIjC6/a2Sc/PAWzY2" +
            "tvx0UjM7eU9Myl6alY6P4fZ1jayXSJLNF7hNmKBEiV0gOEdHQvppa8unC2xscBDPBq0r01CcJHCc4Oo62XHUsOdRJ63HT8MrfDAN" +
            "kXvrIHoldjn0lp196NBBBJlegvEPn1Rvb63b+wEYT3Z41d5aX5x/ETe5iE2E+ecqL1Y2tdYd3BVTQHUByU/+u0n2MjDNq21sabl+" +
            "rfZ4Xh7kGP0GU7Ph4MHsPcGE+AfyiNxcF1PT3lbJRUXJyUUni+DT4DxTo8EuLrlFmm4u4EFPbupmZNxdI5QyNzmou7Egacyext/s" +
            "AsEvxLd5uacb4RVUG2QUdOKDD1AxwWdCLLt9+3ZZLYkkyOzp0z2mTpisRdLRaaw9InRgJ85E8kU83GIkR4ywYQpqY2832sFxwmQ3" +
            "IPm8TDKKSPI77NkGl2y1ZEHEml0PCtnWyvp52poKIkob6msq6tmg+vn00jr5comas6WVlRX1zQ3F0eHb8/n6QSRJCwjP/1tJPg45" +
            "JIJs+ak693ieSz+gx/hZcRnMPuuXfPL48dPJPTV9e4KeGXTTuGChrijZyNDQSBOcC4qGnE4e6WXY19hKcpaankY8rzQ1kgAXFR0p" +
            "wvoRsIT0FdSyyCjo0pEPMpBlDLeyEZKBBa2cvZg5S9zi4ugoNdZN/pODoxMgGg2aKUgOH44hLY4PMJJMK23tHRyAJJ6EKUkGyCT5" +
            "XqwD2iQPpydicgkekjcufxKT39BQd5lPwtZkFFzGFJIW9LQ1lJRU1lTiOGX8yrDEQrF+sJTk30uyG7jIoEugF2Ba0UUG9Rs+WGNl" +
            "RS5STXLwALCLLi6afv1M+5kaPmHcDwhpIIIF92dsZOriYtSrF49zeiE0HvnkBhmYipORwUeS+dlzcm4RFuYJJTnLlm+Cgz89svdo" +
            "xt69e1M+SPkAYTITu17EsIupAwS3gbhJ3nLyeAdwfbg7YowY9eEkrYcOtWaLXThJQA3Wdfw4N0dHOwXJzdokD6k5FhzCw6u2Nn5c" +
            "2d7ekPLB5aaGy5e5YS1IxVt7LvDLmCoLy2qqLje11hyMXLTrUHF+wTG+SJKU8t9rXY16ddtDCtnYeBpjHasBYAyNjfoNsFIKI2nc" +
            "DdXPyFRKLDSYJFKJvJ+BkcYqiPUU5GmMTPsPNjUwCuIo+xojyn7dNxWJLgKWUuZylFcaT9e2tNSePLEnIx9RfvABLhiJidkesUap" +
            "l3Pn0mTz7NmzxXzION2WV7zYB+/+tR4xgu5ytrGRSDqOxojH1Wm8zXOWFmZmFpYvTfNeulFFEliq9TEn/WAdGVbekN56LuZCQ8PX" +
            "lxvYaqXyVCwMXLzMjkBqzpRW1VThApCdGyLTCwrz8wsKCuhiAlTKc4IkTcL+5iR79TA+8g2BvHr6eNHx48kQmkKGv8nFUA9JCGH7" +
            "9TTVGD1uJOf77OMTLkUuwadPM5KQWJoauhQla1iNryjYsF8/UkqN1A+CFAXJ43m5V2pdqq+3NCYHbdqbn4EsWSgbA5EPL+Atx5Id" +
            "63zVQxLVzQE5OuiQHGHDEkp9JEd5MJJpSp1UgszJSkfD2iYMa1vNbjZBSe1WzZUZByGhrKrku7PPFlfUVFU1N1elr9uYipvO8guB" +
            "ZMGZswrr+m8j2euxwR9/c41rJIA8nld08uRx7CcP6qfFkViaDAnqZTB7sUyS11QNgosGGzF76qKBV4epUbfZRaLtp2jPE2aQVZqY" +
            "YhIidJL3x7IibW5tteYkeMs8zeKMYxnAMgNZxmPkw20sSy0XE8ups9l1MDJJ9obFAiQqkRz6wgsjhtoMs7UdNmzYKEZy8mQgafeM" +
            "JdV4RrnOWUoTPukySYWXzMlJO9uMCikZ1tTUOr6SB13iwdTzqJDMsDacO1RShZFOXUFsWDRtrCssPFZw7FhB8X0g2b2Xgculb34i" +
            "jTyVhyCPF51kfcjHLyVrrAbLIFkmMsAluboor2iTRoM5RT9KESG86eZy4qTL45o9QbyfzuWxJzQaA02uXCGgWg8eX+onCShrXZLB" +
            "whZpgj44dvTo0b17MfiJwcBneyT2yK4nlnOpZRJZglBjFtv3ysoEk5XnlCNthloMHv7fL6B9tbW1I53EiXZX11ecbCxBJ3G/q6cf" +
            "VusSxeXMmE/KOpmTlsEi1lZhWHeclycom8v3flQDHOkSn7amyoIzlbict6kkLiwirTD/UE5OQT6gRKGN9pwkTvhgve63Jmng8mkj" +
            "B3mcidxNfjJII6sk42gUdPJkLmSDvfphGZX7y77dNZtA/Y4XwSshGE+ST5++dETTrVsvTTBDCfSKily69YbfolFaV06SXje5ubU/" +
            "5aGFLRo4e89Rtp2CqyWwZJUCIrlYJjmbk5RKd6SnIvIZaTvij0M6IGk/rCskU8tbCaSY2Eo91iRNULZWJWbgfaEXREJ56EJNJe4C" +
            "TVu9NC6/ID8//76S7G7w6qfIUTKtKpTH8/opXSSKZrCLxvTxXqYDNGhYjVh20S2o6GQuNp3TbwV6QS5Y+AnKK8rlJOEjqLgLwO0x" +
            "mx+qKFSS/WVg14/8PRgcZpDLq3uOsT0j5C1jSDHxvAtJIkycWCeSs9kInk7VR2zosR05mpG0t1eTtLNhEz5OjGSSTHKflIPkpDKF" +
            "bBN3bqc2tP7YxHadtTelx1c0fF1zkcc9ZZlgWCsbmuuzN7+1Or3wUD6RxBWEBQjyDJCUrWvlb02ymwE4vEtMIxFkUZFaJeGnLPtH" +
            "YVz7GZv2G6wxNeKHGyi9IMkMRoTB7HdZdTMyNjQKKhLjIqw+EJx78uQRbBRJ1rKuIuo5XpTX7dJPwd2OfOoSFERaSQnJ3r2M5faI" +
            "9dxVUj/IbElepZyEL2AeAy5yHHhD0TQJWcgLI+1wCdMYWztHRyeQ8RNcnZzsLC3NgOQw12kBa7dRC3pa+n7uJzOxFADJR2olFefE" +
            "Xc07LuBKHmZYW8sjzzQ0/O2v4oTyYHFFJW49L0sMnbkzp+DgofxDhw7lZOczkhC7njlTqiIJWcjXv6FOPo4ggeP1xsbqoqIukoTg" +
            "9YnHXTRGEklglqsSl97YhtW9V7D0TDAHXXTy9GkGXR/J49UnulX/lNft05Mua2bvOHpUwPxg7wd7Ynbw+p0ekq8CSTclyXEvvtgp" +
            "yclKkoGMZGp6+gElyUOHs9Nb21slw7rjmJjYwkGf+L01kIdcbOWGNaOsqqKiobkuc2vA6vScQ1yUJM/qkKz8+rfUSRcCCRpZffJk" +
            "kT6WmgGDBskkNUjStJ+Ry54TQYYaDGDQTxoF5WqR7AV4IXZV6mnHcpybVpTqTUa1/zM7+KfgoCCXTTiKQsLUkhtY0ku0sjLK2RLJ" +
            "cQ5Yphs95k/IdIw0tM5IjoLYFUlOIJI2NjJJMq6ZdIM2ksSjj0MHDu07IznIpoy9DWJiC0xpxo4KSCiFYS1NPFNZUVHfCpHOqlWp" +
            "BdlZBxnI/JxD+cxPFosshPLJCmZcfzPrCi4Lo1YOsoiD1CKZp5FOQ2SdNHTJC3Yx7dfPGIJRil2NtGhpeqPGajQQ7+RqjILvTfK4" +
            "kJOXXJJbqrv9VG0FKPccFZKR8cEHe/Z8ELN9x3qulrwOK6GcOlu6GQZIonEVpTskOYqRdBjnONHJyRl71yHisXlKQTKNr7BnFfRs" +
            "6uPBi15YB/pH8ZV0NywzrKURx5qavv7b16JSl1V+sbwSDGta9OqdhwoOZnOOTIROlpbIJCu4dT1m8NvoZA8p/WisPV6kAKmIeHL7" +
            "DdY2r/369dNoehn10/TTFOU9QYfIRi4qNCeDDXiZVeOiMTTU3APlcaWcvpTc2FLb0kg9tEclreSRD8Sw60VXiIrkVDdUTEaS6CFI" +
            "bZIOjjJJVwdbieTqKCK5X4tkTlIVU8ia+HNi0ocmKPfWKVYrHcworyorb2qtSd8Wti4zB8+k9ZMsVZG8zEj+RqI5WctBnlKBlFEe" +
            "zx0wWNdRgn2lfCTvpAtLQkzVenf8Era7UkTUvZeh8T1QqkAWHa+urm65C5kIBD1Be04cZeN+PPT5AJcZbBdxjxKmfpIOvIY3xsFe" +
            "IunszEg6DrMw00NSWNcsJFlJo1YZWc18txLuOju642JTE1+t1N5cuqWgprKirrmpMOr9RYm4VimrCyQrBcnfYvVH9x4Gpie5Rjae" +
            "Jtt6UiZJBo+R5CciA2SS6C41lBhqeprSuaMRnnDkyi+AU3ndyH8aY2XdCA+yukqS6hK11xpbqjWolMkff/TRRypviUX1CFUnAZGc" +
            "7EY2lpKRP+GRFqIc58iwvjjawX7kC6Mdxo6bjCGPMy5sdna0tuhrZmb+vOsc/1XbIHLdzy63w3wS00kgmZ124eefWz/KqMMlr6zh" +
            "se0CGFbIQ1ilrq0mNaXiMhjW1sqEtfPXphewsctsPNvUJfkRFtDLf2uSjz1m0L1XES+aN1afOn3q5KlTpxQkhQRrBushCQIk+xn3" +
            "72fESAIyQ2LJi0NBrPYjNUdqgrpMEl5QpxuvXWsMBqXcFLQHUX4snCW3sLxbi2slC19F4DOZpZJA0s7ecZwgOcbe7gVq4BkH+eQE" +
            "unbE3tKirwnu45njH7otEUjuz8zKgpAHBwqYm8xOLWtvyK9EjqJS90FGw49N4jampoKU0ssXzjW01hfEve+3OzsrszOSLOIpF5c0" +
            "/2Y62aOHAZ0rt1xD23r6NFZZT57SAXk8uD8/bVaT7EcFHuNeRgY9GUlwnXiIBTDxv2A85lJ2uRp1A5bHu0YSUH547VpLyyWOUlZL" +
            "jHuoerdJLsIiTDmGncrTSsxCZJJ/GiOTdJ2AK0PcJk+we87SxMTkScux0+Ys25aEmkgjIdT1ykjmp5fWXW5FjrxSd2zH5VYAyQzr" +
            "j+Uxx6ounqtqbipJ2zp/a2ZWeiatSMtGjGRhtUkCynPnxL3pl3+jiKfb4wbJtd9QInmt8fRpQVIH5HEXK/0kCaQmSBM0uBdpJR5X" +
            "9jM27hEEHI8H9zIyMlKTNOoN9lcZFAsTriNA8uSpK9euXW+pBZAf5yV/AkopLCz2E+zhJAMXdEYS1NBBkBzvIJEcz0hOdWMke5sN" +
            "5STTdEjmFKSVtErbs39uv7j97I+KhDIlpbKmvKKpuSJ9Z2hoWkEW/DZO8hBrGOEoiSSB5CTLLyhI/gZha1A1j3au1Z4WckoHZS7r" +
            "ARmsxCgKO5peLqeDTyd308h2FKJa9JbYmKVFkip7LsL8HtcnzCAUnToFr6nTjdevXbtbHRSU9z95e/5KaokgjxwBV7lnz45Nm9bL" +
            "fc1qlq+++qo46kIVFCeWoKFjRo91/NPLQBKXcbs5jyKdxLordWSlytei7c9krXTZ6WXCsELcszejoe1Hseus6VhMaV3N+YbWhsKE" +
            "1W9uO5zDKIIczDp4EMs7iJNIFuBtIYiR5ZPncGFEBZuE/brgX9bJxw2sLgmQjacVJLVYnsodnOeiqroqSRoPDtYcz+1lqpjiMTUG" +
            "xTv+rJGx1gwBkdQYWulnqOKJJE+fvnINUZ4Mcjn9P3lHCSU5yyNY7aEawaYOSOKogYKkqA5wkuP1k4xK0EsyrYxX6n5uOxZdp7ge" +
            "7eKO/Jq6i3WtzWXpW73CMnMg1BUgiWS+HLrqJVn5m5Hs0fsEj3auXavWA1LwPHVSczLP2OpZBUmCOIDoGRkbGgQd1yhIGpmaDgZY" +
            "Lk8YGSueRQUl9AMMk+/BEf8Jp+gfg0rZ0pK8OLjxf4pOfPLJuY8/PsbjVwh79sTwejqv9ihQEklWIkCSQis5yXGC5NQJdsMs+5r0" +
            "YSRxK2h6mgB5IIu11B1OL+MVnsvby9vE7S8Q9+xNqayrrGpuqy9MWhaYki1hJJXMQoh6SPKIp5wWK/HKwL9MUo52rilsK5FUCOXp" +
            "QcknTa0UCtkPYh3CyZtXNcmDjRTAcFYkNxceKEYnDbGNRKMZ0L9Pt+DOEZ7iH5Bl9fXr16/dqZ0dfLrxf458/Mknn3z8MWnl3qOo" +
            "lXt2cLUkkmqWkycorzSk2ayxL7xgN3LMuFdeYYEr7kubYDdiiJlZn/4WnCS/Lz1dPgrJKUitYCPNMQebwMzyHVmtZ3eUNtT9taGt" +
            "uWTftpCo7OxMnOxCbQSKBw9Jki/FrpgSS9U6Zl25nyygW696/AvVVnCS1H0FtrW6Q5L0Iw12ScYmO70kAR1EPSo7Sr1zGiNDJUkj" +
            "Ixob6t7Lpaj6HiRPyTp5urHl+vXGPPCUtY0/HfkrQ8nVElwlGVhFCKtA2SFJR1dtkr/vY64guW///nQlycLUCtoVEVeHBR6+rLdm" +
            "e1Z9w2UwtVX7YjdGZR5GLdZLUo54GEmqDZxDkuxy38s1NRDx/GskDQZfYrb1Gqpk5yhdNBorpU4iRI1GbTmlzixjHrKaGhvKJE17" +
            "9Q7Ky4NM9WT1lVMuwadOdQ0kKWWu1aagoNraxtoTHOUJjhLsawyQ3BQhJyNSRR33ZrnxcREFSRuwtixwVZA0s+B+kro/KJtM5xV0" +
            "IJle8XP7X3eU47VaPO75MSP+clPN5eb2puKkje8n4bhPJhtll0kePKiXJI9dz5WdP88inpqahn8xC+nWrUiyrY3VCpB6cB7XDLbS" +
            "IYmqqC2mpr0MjIzVyQervD5hdLK29goK/nGa4OBcJUzZokoIhVy93nI8aNOmoKLrV1tqP1agpBLsDkAZsQnVUlpDwM+5Jk/G+JWd" +
            "cI2jvvSXxtq/9NIYIkkVPSLpMMISSVo7vjFfQVI+CwGSmZWtH+HSOmFY2z6JOd/UUNnQ1laZk7AsOvswc6yMZFaHJFX55LlyQbLu" +
            "XyT5WE+DIAkkqmR1ZySDjQcP1s5BeF1HOEEcQ+/7hEG3oDyXbmRq4XNuffFRN83JapE4nsrtNaA3uFaO8pRKGbVfUaevsIwyKPkq" +
            "xD5//6tAeQIj2CPMwG4ioek8oZW4XFuQFCb2T+wWg8mTXSe7evA7LCeMt7ExNzcbaOs6x38ZkkxX9NZl0RxBTmZFQ5O8fLC9JuZY" +
            "Q1NdfWt7/eGEzRsyCrMFSK6WdPUYw6idTxYL61peXn6Ok/wbkuz+ryQgYFuvcdt6rZpLByyPa6w0WkmIFklaJ4DHHUXVV6pdemlU" +
            "jZOG2Jd+6bSLxiiYvzAM0PRqck8d1/XIunLtFlPK09euXW/8FFF+/AnTyiM0DESJJSPJ/OVcGq4EkqiYUhsI3YrHrpJ1pWVMjORL" +
            "EsnAtdsSk5JII1kHCJLMyckuyKyQtqC3t/+YurOuuamutb25JGHjqoScgixBkjTyniRZwFNefv4T1rhc86+S7N5DjluvX63Wi5LD" +
            "/PB0kMZq8LMKkhqNBkIevjRAJtkrt7r2yoenrpxW5pb0NePHgzGSFSSTXYKw1yBXX2ylK2BefwoGUsFXbl0N/pRQolqegLgHSe4B" +
            "YWopOijnokp2TBL8p0TSbcJYWyJp5zongE6ahW3dh9vOiGROZmW71Ppxds054NgEmpm+zX9rTiHv9MnM5DlIF0meQ5Is4AGS+Qa/" +
            "Ntrpzoo713COB+WKkuSHKkGSxzUuLlqddTx8VSmkoRH25Zz68MMreQbdDfvJX6OSbDcIZ41cmBJ+WI3bYKs/PNUFlNXVV65fv1sd" +
            "FLwpKPdarUse2FeO8iNUyiNEUmKJBpaMKx6IgHXlK9Amu8lNsePHT2Y3BI+bjK2y9taWZmbmFsPc5wes3ibasXC4B80l2tZDQLKN" +
            "J5RfR2Q0/Pg17sgqSIhal5TDXSN+J6sHoI/MIid5UCd21SHJl51dbjhq8Ovj1u4aNseDHK83VqvkQy05HWzlYqWXpBqkoSHkGI8Z" +
            "5Z768ErRbI2BEWtm5iSNWfsdFeoIJnuV6CUpvar4g8brLS24PDa4tjHI5dLf/4bO8mOWVx5BA4skmbdkESwjOXUqdsFycXOTrucm" +
            "km64gtJjOujky7aWJiZmMsn9Qqjwln3gMMSuNYzjjxk7Lrc2gYNsLUuL3RiXc1iuBPxykuWfXGCbJCF2PfirSf6XqAmQSiqMq16S" +
            "x61c7kFSgokLWk79BbTySnWRkTRfwNwphLr9evbG6Z/cU50IkoS/VPkPutpyraUWJ2qvNAYHJf/967///dO/ighWaCVWe/4dJDF2" +
            "TatnS+u2n2tubgDDWpedsHbbgRxFSefXkDxPO0Gr6v72N9DJXt26dfulp1goT3R3YYVz5Hj9eq38Q7vyoa4EqUgquz94xGMoyxNG" +
            "p/5y3CUXfldjUTfwpspTLc3verlozIwMgk7dg6QWSDSv11uqXWYHX21Mhhj2r4jy009FMoIseY1gx6Y1ioRSQXLcZElYVzNd9OyF" +
            "Nx862lqbmpqZWzr7hcokeTAqspC6n3/++R8fFLDlg80lSQlbkw7j2sFsRbmcYcySHmVrkyyQSUIScv78hYsX0U/+jUj2+DUYe/To" +
            "1YufLqNKXm+5dqUWHCWlevhei+MVUElAOfxZQimVXvuhmBoZqUEaGgRfOaUx0JwGy1lkbNzLwMBQ2qdkZPDs6ZNG3YKKrnzYOcjT" +
            "ao7wT4OX2627jcHV13DuZ/YeIPn3T+UKAQtg4z9gB5YySqVOKtQSsbIru+kOS0frgcZGfcwtnXxC9JOEdLHm5/aPsKeuqbW9rfLg" +
            "7q0JOSyFlEhyYYdZnKkeksX8pPkcopRJfv2rST4BqSRTyev4am+8oisyyCvBg5GkC5F8Vk2yn7EWyZ6a03/JNejX7fiHp4L6GuO2" +
            "QdZcRxFPXu2148ZFtVog1f5Sj0aSowS5CxlTdTBGPh//A5WS+UrSSqoRYBvBJhG76iM5VZB0nMxukxEkjYxMkGRAByQL0mt+PFbT" +
            "1taEywfzEyO37s/JytQiKUxrJyQLOybZ9diVinqyRvboJYU7EEu0XL1Se0WvAMcPr5zGNa3CvkrGtT/TSXXAY2hsEPzhhy7d+xlq" +
            "co9reiXjBnuX7oYU7/R0qb4Kf1517YcqiOoomT+jDbL66i16yV0/7gJxz6agPf/4u2RfP+bnlR/sAZJ7cPZZdbylTycnM510c0OS" +
            "rvbWA3sZmZqxuRDIQjJl2S/OJy82YU9dO0Q6WQmRSYeyM7NUkp11UDyQ1FORikjVumLZTULsygKev9X9IuvaQym9emF1h3lJ/Pm0" +
            "sD3z+mH+5crxwWznLidppWit0yFpCsb1uJGhSV8DSDdO44SISy82w2xqdPovyOkKj1rprQOp1iV5neQaZJXB8Isr5aefXsK08sSJ" +
            "o0eOklLuESQXz5s7nSeVHJ8riQh7Jru6TXWbOgVJOttbDjTqbWpuae/ut5pqPBlaJLNwlyTe09xeX5weG7f/AKhitn6SSksrIp6D" +
            "eE4pSJJGlpBKnmcFHpSG/F9HslsvSSWRY8u1zknmWr2qpZMorDagTdLQUJPsYti33+PJVz77rDoY9/owkBrjXoxcx/z0gkTXje+u" +
            "M6UsCkoOpnLO1xylwllSiWDHdqkAK7omGTxmTrl9HYdecjKzrs62YF17mwiSiWl0qKVFsoKWnVWeSU/Yl0PzsR3oJIWunZMslUgy" +
            "lQSp+9U6aRBcS3U6BrKl8R46acV08tmOST6hDHm6GxqaGCSfyg3W9AA3yg9DDLpZHf+wi1LNoy8u9AkneZpvhg06xkkiyhOolUeP" +
            "UrWHjriUZyKcpBsD6SaVBOAxIzlhjPUQY+M+T1lzkkkKlBLJclx2duFMYlrhoUyaj9UmyWHqsayIUksnuZtkOwYA5K8kaWDQ3Yir" +
            "JAMpSOpF+Ze/fHYaSfJ741R5SD9qrNMmyQIfLNEbGhvywqwJ7t6+8utAMrnGSFaLHb+b/v53hatkYY9UgF28mDenc5Kvvioi1akq" +
            "FWWr70ZbDYJ8UiKZoCR54AA5yrTy9ubKsvTU7By2ailLV+QanYoke6BFkqkks641ALLrJNW29XFQyUYlSQh4aq90QtLlv1+V/CQn" +
            "qdEIkmba5pWHPuAr+4rDSY3ByWtX//KXLpLUaxrQhNzCMxG+XyLoKA96Pv1YHIwcpQoBqw/IJEUriIIkxLBu9Cn7fIxMMnRzQmIi" +
            "bxpQksw8VldTkpiek33g8OEOSGpFOkIl9ZA8SyTxTAvNa01d3d9+Hcn/etxAVklOEteryiQ/+0yF8rNql/92ebEDkv2ksw4teaIn" +
            "L/kYG/fTGARf/ZcwcpItkC9Ji0SD/85RXmJKKVCyHgJW61H1ZylJummRNDQxM1OQzExXdvJg12rWmTNpQPDQgQPYk36gKyAP6vYM" +
            "iM0fWiS7qpPEr7dMEo8lryq8JJBUyBX49Zlarrj86U9/kqNXK3SRjKSpaT9NP147N+xQuhtD2Noxu7/8hWurGp2WvW+8df0WkGyR" +
            "9ogGnfjH32WUkqtEpdyxCdSSbWBSK6WHBydJQvvSsC/2xSF9Tfo9iRHPqq00na6MeA6zWdiszAMdGlbZtHZGsrCQ3euLJEvRuEI6" +
            "eZFIfv31PzKUJDtoA2H8eoNwN9nTgKmk4KgmSfKZgiaoqMuLf3JRkhzMSQ5QRK4dkuw5O9kg98qHf9EHUBI9SlirEPgU05Bbt261" +
            "FG3iJDcl/0OyrwwlK/bsoXYQXuuRQLKbDj148EqxDr/9UJA0t3HyDNi4LSktKW1fpsJP8vn0rKzfgKSkk4zkhYvUMfA3QVIVzNyb" +
            "5H8ZuNTiDiyZ5PWrekShk1eTu72qnyQWeIz06KSRJFi9a0y+IiHjEGWS5Ir1kVSgvIp3xNxCwcMtSSk/ESQvXbrEUR45coQOuEQz" +
            "iJqkhyA5mZFcrEXSB0jSPp77SvJvXSOp9JAM5u8MePPOtZbOSCpYft6Cx5OMJL6TSfLFLYbUjqUPI9pWl8+u/aVj6cgv4pWVkiDJ" +
            "FiJ5p1GQ3JN8RJhX5iqpQAAkccpgD1dKxVglCLexsmnFbRMYvI7oZ2ZmYc91Mh07l1m5DtfW8XVnMkdRxtPNQjrAyEgW5vOyKyvx" +
            "IEhR42Eku5O6KYznPUj26qGpbuRekjvKDkjKKL9sOamRSFr9UpKaU3/plKR43zFJtK6NjORt2VHu2fSp5CkvySTZEdcmdQFW5S31" +
            "kuzbZZLIUo9OZv0SkqWCZOWvJ9nbIPkb+VySx650HSgT6YHSwH7RkjxYNrBKkiyflLnpkjTsdvwv95TOdRI+EyRvteQyR7lnT14w" +
            "i3kUQc/RI0f5uTPrgWXhq7KZGe0shq1eXsSRNqYRSRNzJLk5FvwkXVfISfLgVUmSn12polZ+ktUBR5kkxTsflZ4rOycbV4p4jhr0" +
            "6tlbTbJTlihGlxr5jJ0geb1RyNVGBVOlq/yyVvMqonzxRZ6GcJLsOIR0Uo+TJJimBrm/GOOVKyrjgJ9eI5K3FCT3JCf/4xuOkjtK" +
            "5imPEElMK4nk3MXSRlgpHcGVzXPobtl5nKSZhd2EmbM2xlJrHYGkuwnEurMDCp2USGZKyUfWwU4U8pA0TSAK6OfKz0mtH6iSSFIG" +
            "2bsDf6nm+IRB0DcSSB2SElFtkp83Bo0ejiStfiFJI1MDlw87hviZzFIZYn2ma+oZyRu3W3IZRXwL+vQfEklFzIOzPxJJSebO5dW7" +
            "jkjaT5gZQCTTdUgeOnRAX7yT3SWS+fI0ASdJXlJNMt/gd7+QZG+DIiTJQN6DJMH8/HMieS3ZKsgFcpFnn31WRXIAJymKAz17aumk" +
            "QXLjZ52Q1Cv6nPb1llvI8nZj8h5BMm/TiR+/UZYHTsgNBDtYfSBQRVIEQIgQDCu74kCQtBw/wfOdzUiSmrL4fSFE8oAsyC47+6B2" +
            "NSCrU8PKhS1cpuEeZlvJuH6NJJuO6SXJHuqF2bO7Ea3hbeQqyeuutLu+kT15TQkTOH5O8l2ey//Ual5ElJKn1Eg6qSWEkCqu3TWn" +
            "r3/WVYCdgbwKsQ4nyUwrktyz5x/ffCNlIty+HuEtWpt41+TyxaKdWXhNYom71OfNJZZAsr/ZgIEObtOWbNwm7vblF1DuO6CWrhTo" +
            "OiApjabzU2YeuX6NKtmUb2DSW4lSG6s2yV5PsLZzCaREUiESyc9l+ey70y5XbwVjr+S9SRoJksaQun75L3IUL6pbekgeSf70R70k" +
            "IX4VXelssa88X8nd5dxOSKb/+0jyWt1Hcg5CthV18heS7GVwBOKdRmFbIRRs4Y2SKmn88tqXX375+ecyzC8bNce/PG2kqNjJpdd+" +
            "fY3VIA05SYPga5//EogduEiS20Dy9u1bt68l4zU0e0Af8ZagEwql5DU74HiU21e5l3k5aaaCJt1vgEKHIURyLJFMSJRu95Xv1frV" +
            "JAkh/yjp5EcQvCJJHJ1kkas2yd4qqmRkdRwlGFfZSYoijw5J5PjlFyQCZUtu8NWrvJD+LNdKUkhjppXGWOYxwttAWGYJGtlLgPys" +
            "CyCvsjdtfRQqee3ObZCWW7evA0WQPXvoQzIjqfCUjOURflK5iQ/kSSu3JZa4+AXvDoaEctzwoaZm/S1eEnvrkujqlzSciN23f39H" +
            "FPWWdUDAi2rtxiKMBQWSTn70EZlX0kkiSX7SuHdnok3yd4+5VJNPZNEOI3mbt6FrgdQi+c9azYfX8jSYihDJAYKkEW3KQjE2NKKW" +
            "6L59WYLZ7crnjB0ivJdG6lFDZfj1HZG83XL7ei4oJZBkK303ffqNUMpLIn5lJNlRJTsWESSXi3FZvmFiwYoFizlJk74WL7kDyWiJ" +
            "ZHpaatq+X0yStaR3RPLMGemg+VeQVEeuybUispE0UiJ5XU1S0GQkvzhldPzLK1TqYTo5mPlJU1OwsYZE0EhjMPt0dZGLgcETvTVG" +
            "Ro+7fPYLRB9DBcpbjOTtOy25HCIKmFd9JOXygIIkHxkhkrypYHngwsVz5k0d9yKRtH9tDiPJb/dlJA90lSQ7iuQVIX0ggSSq5EeU" +
            "T5KfvPhXnoT8CpK9ilj6rzCut1vu8PZl7Hi69t11bZJE84trLgOCP7sePJiZ12c1gmS/flaG3YJPVlcXBYNfvH7j29vXq5NdNAZG" +
            "Rj1c/vLrSAqC1xQkbxPJO3futuQpSOYl75HM6yWpZndCHhZhvlJxAxDTTEFyOV6b5zbmxaEmSNJjvi7Jfb+CJFfIQyqMapLnzqlJ" +
            "/uNo10iKz5547NlLujoJP53rHCTJd999qUPyi8+/q9W4fHijFs2rdCDCMkqj4FqIRW7ebmk8+Rkkn59/AUbw+ulu4DBPdQ0iU3qO" +
            "Ef9WOfLiH8BNgty9exf+rcfzlLLp76SUnyqPRJh9PcJR0o1561UwFytmZiF6dRs5wpSRXKWrkx1aVyrQ0XtkSu0B9DQ9UmmkBJJQ" +
            "fsQr6ETyryINydAb8cjnWL21SGK/MoiSJLzO77RcV8l333137Z86KFtOdjv1eUvwAMV5My0GNQ6+dpOx+PYmZZ/w64svbp800HTL" +
            "7SrFz2WYjQqQMtFbDCSQvFOk1Mkjmy79pEgpBUkR9OzZoZ/k8g5J7lSSTP8lJOkePEEyX1tkknx6UpD8m4KkoWEnJLVKdXn8wK9R" +
            "Nq74M2rRJvndP1EIpYh8vmpxyf38+1ojTvJZoZNGV77iPBRcPvu80cXIyKXrEIE+f+3ocoR/K1EkuXsS+MHbkSP4CxzlT3L0KplX" +
            "qtp9ICrpO1QkVVEs3hY8D0j25SQjYxM5SbzwTsWxE5LZTCNZb11+/kEtkLgDvYDK59Lej/Pl1DGAJL8mP5lh0Le3CYguSf7QQDwi" +
            "ko8bnhRnt40KkEhSYvmdQIk0lWr5+e3TLlc/v52rkQ5EBvTv32+AYdDneuXLXAON0Yes1EfUZHq6IL+4B8iWuxLKu6f3HMkjkiR5" +
            "ed98o0R5SYlyjzh1ZhfLrlfCJKCBQHKBRNJ9/io8C0mVawN8ZkvvCbN8JJLNF2HRmjO29lyOXQsKZDfJroNlDeiScSWllEjqwOT5" +
            "pJpkLwOXakHyaqOS5O3rOvKdRFJi2ZL7l69+aMSSnWRdNQMMjn+hl+QXV7ppuh3/vIvyhQD5JcVbcgDGYmqyrAzl3cbkI6SVnGby" +
            "37/5Ro99VZDcw7SySyQ3MpJpEkl2SImHWx2TzOLDy2xQi0iyCLZjkuUV5+WGga6SlJoFwLgGS/0UgJJ6Bm6Tdb3DToywU0ZNUqmW" +
            "n//QAu9vHzdip828iG50pQM411z69gvuIsYvvlQIkPzuukQS312/KwkwlZ0kkfxUrZQfy8dbInxlvnI9lzVKWR6oq5NpSfvEaiUi" +
            "icdX+KADkgBMjKEjVFbTYbepaZHEfqyzvGGAG9e/CZL5Bn1NJNHjLdU62Vu4yVoW6l9TmNdb/PiPTnNvcQtL3vLbb/8pEsuvvvri" +
            "i5uNGkknNZrBhsFfdsDnZrVBX5fPukCRiUwS/2K1fbh1VynVyUdkkEV5H6t1UlJKJCmx3E7XkeqyhIxyvu9Ue07SLxRI4hUTvLku" +
            "nRRSX9tONsOIJpVtNKOVLZiB5PP9kWqKFO/Ip5MCpBTwNB00eNKkT1+gCe/69unTx0QZ/DzxRE9DJcluvR5HN1ktk7zGVBJe53dY" +
            "AZafy9+Cn+WNG/DuW0JJwY/4iX/F6ui8Xje4ewfGFet7RZrjnQBUkpQowt/0HRMFx+t3VCRbkmXbCiSPfvONlIhcuqTOKRVauUOX" +
            "5PLlYUByoa/HGJnkzlQgKTqyOiQpTpuxnsNBHpJyyWw9PpKT5A3oGO789a+Vly/LJDMMzE36mCFJMxIVSUNDNclej2kuSSR5UtnC" +
            "A8K7LTJJOtFlAvr4LQr8gCXluQ4xj9TBbAVBTYe0Wq7fuLdCfqkSAkkGoUOVvHu3KO+IFPFAzKMT8giURwVKYWLXr49QsmQkA+dN" +
            "HUcknd19iSSzqWhgFSTFhbAq0ypVc1THHgXaiaQgeeaMNElw8eJF2U3+4x9gXXv0B359OUcgqbSyNJ2hJGngUqtNEgwsukmIefSS" +
            "RJYcJVNIMK/f5Qrzilt7Xa50RureRlUB85+SQhK+W+wd/JvuaJGsViqlOuRRecqjklYSSbSvEVr2FUj6zyGSfYDkgtCNsanpxG9/" +
            "Zqcksw5KTx7K7ohkgZpksUwSAte/KgIemWS/fmZm/XRIgvQ0UEZAVBeoVpO8dr2FpdwdkJRQfsXki6++TJaWDgy20tzbE94Do5Kk" +
            "wqzekqVFC+TdqyrzKoU8n36qLxFRG1jJwgqYEkkT85dfm7diXVxqmqIDnVIQhXcUNDlSxdWUhxTrP9mjArUcY/3nEsmLylod+Mne" +
            "5r83N++PgjR1SPZWknzCYM83TCUVJK9f417oNotkb+MZIGN5U4VSJhnsIrrsBltZaf7yr4GU1fGfCh95Sym3tUleU4Y8J/Zc0q+T" +
            "vI9Ztq8xgqbEk6Gc9xr5ySETvRasWBeLg1p88jxzn5qkBFTNUApThRzS1UhF5MoqdRcomeTZJJLsYQ78fm/+B3Mk2ccE/KQ6kFWT" +
            "LOI6eVVBEl7+DCXnqCR586aMUiJ5TSYJKI1PKU3oVyKS+eIXKCSFx0qQ33UOEkIeRT55Ys8JRcijQ/IDbZJoZLVIenCSr3WZ5EH5" +
            "9maKcPIL8vXV5+5B8q+6JP/whz8IkoY6JKV+gZ7dTgqSctMOWbLbQin5aa5aKW98/70C5he3qzWzZZYDguQ49PMvPszNRbLatDrB" +
            "+K0kAuN3N1QgdbwkkMw7IpEsgvBHEfIoa68nVCQ5Rx7FRkgOEy+WHU+9dc6TfEI37FRa18z9etrNlXZVp+lK9/hDCPeSUjZ5QVHh" +
            "gXzy4O8szFHATTKSAqIh/6gk+V9G1cJNyiSVKNVy8+bNm4Lk9wwmkvz2hzu5AiX6SqMPv/qc0/oC1xQG6+BSJxySwJ/1pYKk8Mu3" +
            "tERXJYGkojJQdESbpKyUVEbnLGPYzZWkldsjhI3Fm7kWzJkwoq+pyaCJ7jOJJKCE2FS9B10hKsuqQ1ErypGkQEWS3CT4SbkykCGR" +
            "NMNsUk0SHylJPmZV2wFJZmDv6JJkML//4XtZLb/94mYLZJSzaR2IlZWLJhhPLxHWV1c0r7pYHf/qi3vLVwRS1keJ441bMku087dv" +
            "3dVD8riSZNGRvytIqlAiSUkrZZI7VCQDFyNJE5OBju5+qyJ2pYHgQWNXSWqhLMA5noJCHZLKrR9I8pNPOiL5ewmkmqTcOWny2GxB" +
            "UtESyVHqU0rO8ocbN374/geEyV3lV3da8KpfMSeiOf4lA3M1GIPaK191jeMX7M/6Xg2SON5Gilzu6CFJCaVMco8gKTJKtac8skcI" +
            "oOQwI7ZLueWawAXTJ9gaG/axsHf3fy9yJ6okYCSUilxDGeFIddXswzkFHfnFAhVFanU9U8LL5+eQI4td/8Zj14yez1gQy6cUJOWw" +
            "x8REQdKYkpDTCpJKrcQf2R2s+OjTyh9+QJJfSXLnbktjrobvkQCUn0GE89kVrP1ogr/sGOBXX8kPvkJT/S3ZbXiZMIg3Mca6dfOW" +
            "4p+gF+TdajVJPWnIx7KnFKsmVQZWjnvWBM6d6za6X58+Fk7u/ms370zNID8pk0Ri1GjFOWJoynd9Zud0HOHokGQnWh8xksK86pI0" +
            "NzM1NdEjBmKaGXTSYJMgySd6JLWkCBZ+aneodqeD8iYjKWnl9199Dzp8NdiIs9S40G33eNyl+fCrL2ReIt5VkZSf//Zbwsg53mB/" +
            "l8oq6AV5525jnpyGFOlNKAVJKeihvXZKXylYrlmzYO7Ucf37mNg4uwd0TPKQZE/5iWOBqpqT3zFGQfKskuRFHZK9gaQFwhTJZGck" +
            "k8G4SiQVmQiRhNifVe7u6IAkkj/IBpY+/HC35bSLkZGRRvhMtkjrqoxNGNCvFPC0RFJI6a9Sk9SDkWqLxxUkdRNKLaVkjlIiGSOH" +
            "sEQyfM3i6RP6m5laEsk4RpLqqjJJRQGAccvJKdAKdI7JGAv5JelczhQrdJL5SWFcFSQNn5NJYszTh4uSpOhqxpMQIMmykKsqkjzu" +
            "uc0K6rowJZIKG/sF2Njak0V5oI0urwpDm/tPBbqOCSpBIkq9GPWoJH+t3a1NVqYhKpJ6lPKI0rwqFFN0hSyeM2WQhbmdu2fA2sg4" +
            "EbseZG0dfG9dQTbVbhRtAKwuV0CqWaDKOhCbwj0WCy8plkiy/nPSSNzFw0ge7TOMKaWFuZlK+uojWdQo6eRVfSS/u3X7O22UapaM" +
            "prCxX/GSQq2LQKkJ/stnn33+5fdf3VuEiyTRR/KOHtsqSN49nXdE0kk9JLU95QfaJBnM7ayXAEgOtbSw9/T03xilTVLcicUUTy/J" +
            "AkkhtWMcLZClkkpe4PGOrJNA0tLSQlZLlpB0RvIkI1mrl+SN27f+eet2F0kK+eHO3WvBmiBRLHBxCQo+fvXeHH+QOf6g37TeudsR" +
            "yTt3/78iWSdPfNxVksJTapFc8MZUIOno6feeLknVYMe/TFJM3AmSf5NI5neBpDSWbnCysfb0SbKutdokee0aUH75z5v6gh4JpSof" +
            "4T7zLi4ieFUqF7j0C+7csH4v/2E3FR5SRfKOvmhHkLx995tkXkA/cumbImW5TkXy6Al+YCKxpGqPMLGc5PJ5U62shkz2DVi7YWsi" +
            "pJOZWbzlkV3gk5OjS5IoFnYY5GgxJDl79qOPSliF5/wFEe/wYh2QNLOzsbFEseAxLNbTFTgVJJ/QR/KakiRWym5/989/3rith6SC" +
            "pUovMdUEM1sbrNFIeclszYc/dA3kD+pQ56bsqfWHrRLJu1LPwDc/nVTppKr2SqsJ6XSLFk3SCtiYmHgQQslJTgeSVkDy3cjoxNT0" +
            "dHZrC1+3nKOHpAhs9DIsOKYXI5vsKWUg1SRRJ4/9HkgSSwuBEs9FhGr2VZLs2e20TPJqBySxVeCfX964fadzkj98r/Z4EMnevV5b" +
            "FKwRO0I6JalXI29Kuih8YWck7+AhJSP5009F+kl+rCC5d69EErSyQ5JbkCTrQ2YkD0mWVEmSYtPCDkge65Bk6S8jyYWfPOsnWauj" +
            "k7xv5zsssmD3zm0p7tGHEmkKhowNucu7dxpPUzoy2+rKDzr0dPVRF+SdO52CvCuBvH23JZeUMu90S6Owruo0RK2UFMF+wCWea+UO" +
            "1nO34M3Jw62HjJmzaN2WnYnpmHwgSeYkCwq0jzkKZdFTAZALATLCM1K4w43rJxXKJh6yrsd+P8qGo9SBiST7qUheaqw9eQ+SxBIP" +
            "mG52QPKmmuVX3ytB3YTEBK90cXH5TMeiiu/5Xp9dvXn7l4Ckf9fd/6Hu5dqWrpDktZ4PJJTxuznK7YASSFo9O3T8nEXhQDITSLKW" +
            "VVLIgnyRacjJoiQKRaTUQ497PMulpFTatHz+EyIpt0gSyaedhtlILC3ULLVIPmHQVZI3vmMob3dKUp1f0hMU/AQByuDPdSzqzdtf" +
            "foYf9Kjk7dtdA6kiefvuT3kn8k62tLT8pIfkJX0kFRKfgpoZQ0mlNslsIpmfLUgWFqg18d9B8sdjFhP/NZLyWPp1BUnSyhvaINX2" +
            "9XuBkuEUT391txoyEha7St8LAG9+edrl+A/ff3jqS/HHqAwrvLtzT5B3FRyB4N3a5LzGlmst11QkLwmUJ7St65G9gmNKfAoIaiUo" +
            "5fo1i+dOGDL42XELFq6IjE3dT9MBouVRp5qqr6h6TDfjkEWgFCQxnYR88q+XpY4BppPPTRxlJ6G0sLBQw9QieZqRrNZH8rrCU96g" +
            "DklCqcLYGUnZaLYEu7howE9+rwD5zw9zXaw0V77I1WiCr3z25Q0Ad+u7L9U6eW+QapK3bt+tbcSdbdeKVAeUWiRP6CGJMCWSEURy" +
            "CJIMk0jm5/MmcmUNroskOTxOsUQfyYu/mKSZKp883bF11SZJBvaGjlL+oG1bZZISuDsnjVApOUp4/9UPXwYbYUWv8UNqX3cJzj1+" +
            "6nhucNDx7ySSd+50GSQnSYfQLdevX+N+8u/q0oBM8oQgyS521kG5Y/2aueOHDh0yeV5gOJA8iCNzwOpQds5hPLUiasI/dpg0gh7K" +
            "j8+qTGqJLskK1iLJJ+6oS/LY80DSTpulbGB/r+jj6Y35ZBetq8LAygqp4vgDq9KoRCjlSQh5cr/kOgxP38ilqUuXxs8wQwkKmv3q" +
            "ixDhzg6yyr3O/vAucVR5SdZiTQMHjOTf/672k0qdFJ2xEsq9Esn4ePCUaxZPHj5kyPh5ELvuTj2YzyatgGTO4Zycjs43OrCmTBvP" +
            "8gelEsnSUpnkJ4wkxa4CZdOxYZPs7XVRSjSfVJEsavzmZJF+kt+pIh6J5Y0OsxCRVKpQkmf86ubda7kal+ArV69+mHv8CqA9xbpF" +
            "NFdouH327CAhVrnf3b7z60neUpD85u/aEY+sk0eOHtFVSiBJQSyRdIMs5CVfFUm5Q05PutERSaGM0kNBskQmCSArWOuHkuTZUX92" +
            "UpGUWDKST+uSPK3XT+ojiShvKlGqSP4gxaw8gMUPpJdYWT9lpIHARxNspTn1HYBka9SDg13EGkCO0iX41NU7N7viIvUYVyIJfrJW" +
            "y7qKPOSEVHqVHGWGDDOVSKZAAAsk3xhjO3rCTCSZdkirKFdQII42tACekQuqMkeJ5dmPBEk1x/PnmEoq27E4ScexDnZ2KpgKlk8Z" +
            "8KktdqrV2KhNUlHjua6L8tt/fntTi+QNbUcp1e7k2Od7UMva3CArl1N3G8HOShVZsKzAUEkSUs/gK9iqwM4+ugzytqyS1+7WntRH" +
            "8pI+kkwUOpmCOrl++dxxDiOnLH0/cldK6kHOTx5FJpIFHRrUMxJLhu6sUhhJGaSwraLZlevk1/84a/eKo+NY+1Gj9HhLCx2SyR2T" +
            "vPadXq288c/vOtRJHTepSEmwetfS2Hjn5t1qCHKClCDVJIODg4Ku3iVfeQ+QKpK3ZDepS/KSln2Vg1elgd3NSFKdZ/k8JBkYtiUa" +
            "rOuhQ4Kk0j12SvJs10l+IpP8q1xA//ofx5Cko6OTk71+kuYqksGNjaePn5bTkC6QvPHtDRXJGze6QvJ7dth1F4hiH54kCoSSBAcF" +
            "X7kt7YP45SSv362+9I0eRynrpLQCTWglhjx7PxDWFVAiydGzA1dviZFJFqhJFnfoGmXvyIgJcCLKUYQ75eVI8qJCJ+uETh4bdi+S" +
            "ynxydm1jdR5PKLVD1+8UokZ5ryTkq+8Vcc9XinNoqs/dYX3OswVJHZSolbkffvbhqQ+v3r57r+KOHuMqkfxGy7oq8hCWiRyV7StJ" +
            "KjCVSQ6fGrgucmdKWoaUQ+ZLHNUI1XXxs2qOMkEdobtDmUoqRwl47DrK3ZVYjpVR2uiS5HeHWhHJS/pUUkpCdFHe0EGpVsCvlCGs" +
            "9tnVVzevuij2HQfpCl7sHORCypl79d6HIDJJPvPccvfSp998o3vWDNb15ImPtXJKhhDingwUIMmKA2sWjBszdOry8OhdKRkHD/IU" +
            "kkWsCoxnOqzfqFF2TJLK5xf5DKzU7PoPrAycHefhPMHppXHjHJ20wh5eUFeRNKoGktxRapP8rmOSN+7cvqmnc0ACxxRRhyT7EpCU" +
            "qXVEMhi3tYK4XL17p9NzSX0kW07+XR9JKrx2QDJDD0lrTlJoIpKk0uq/TrJEP8m/aZN0dnJCA2uPiWVnJHv8Fx6G5BWdVFrXxi7o" +
            "JBXT1bUBPSr4lS5HOh5RkgzS1spgTnIT3f+RvCn3jo6BpWf0GFcOshFIfvPNN3ozyo9V1pUMrC5JSEO2LweSY7zWRCDJAplkIUWt" +
            "rHzTAbyu6KIycj3/yfmLcg4ik/zHR5PfcHd3dn8FXaWTnszSXDFN0NsEG3mO6yepyEJk+fYGQf3uW8wSbv7wgy5JlZXVKzevuHSi" +
            "kERzk3TbQHJwI5FUKqayaqAbuALJawqSCi+pVR3gwk0rkUyDh1joidkRvnjy2LFvhEXExKfKOsldJG3y1EORBTNdJSk4fvLJJxcU" +
            "JL+WdPKjKTM9XweWzugsX1LkIiL0UZPMa6wtKmKOsusk/3nj5u2bvGzXcdDaIcnTLp2b1k3Bm2SUwac7JakT7qB1bZRJfqoiqVDK" +
            "o3pJplFGEh+zfb0gGcdIHvsFJEtKfnuS4+07JEllHmNMQ04eP3laSbJRPp+8rrKvjCQujKDiALVL3dRTcRXhTgckb+S6BHUszEkq" +
            "JLflrjrquaOfpKSS11pqeegKKNWxq7g5TSZ5hBnYDC5pqZSSxG9ZH8hJpqRm8N0OUtZxjJ9tqEGWdqyMH+kQ5IJO8jxV6iq1Kjyc" +
            "pKc7onQFkk6Oo+wUISwnyefUe/3O+DEXCl5FbUDlJ7X18cYN1tNDGslb37hayiC//fbbe7S2/nA1uDOIHKRQSoh7Wu4q63Z37ugz" +
            "rjjQ9R1TycbrnZBkKPmdBbJeCjfJXCX4yh0RCyaPHT8/PJJIHlOTpAFWXbco1+DU6Eo74shAfnKBkVTkIP9gJN2ApOdrUyaAVoq4" +
            "R6WUKpI9NRS8ntRDks/3a5O88c9vb+qIQiPvRfKHz4I7x6hSyT17gmvl/XR6Sd5ktvXGd4wk3nxS/WkHJD/+WCapNLEZCtmbgkX0" +
            "iEBGcmfK3oM6DTnF2pZVkCy9F8lzOiR5hefyZV2Srr6CpLMzlQic9JLs0QNI9jbpdVoZvKpIXtNPUk4mb9y8qRz5ESSlYZ1v9bVD" +
            "Xgly6Ywj7l5VmNY94Cavf9jINljc0auRN/lCC2FcgeTpb2Q/qWyvu/TxJb0kM1QkUyHk2YHWdfzCDVtigWQ+LSXT07+hJ7r56CO9" +
            "JM/qYjzHGpb5Mchf9ZD08PWRSLq6uvIAVq4RSDr5BDlKCF6LuKNUjcOKNnSleWVtA7IqqkoE7ORRIqmXo37TqsLISG4SV56dvHM1" +
            "edPxO1c/vNqijZGRhL8Yx+bJgLBbFFoalSRl0bKu6rhHprmXiugRy6dOmAAk41NSD7LdnToQS0p0QH4EJHUonis999FHekmeo3jn" +
            "k4tyv4CapJ+Pj8/M16a4A0eA6YQGVpBUWVcUk8ewhq6llI2dkLyhNqs3vteq9uiPdKTRum+Pu6hSR5VV5eqoUMo9yUWnk/fk1eK1" +
            "r7lX9RYFGEkBkpGU3aQSpdxhp4/kUS2Sa9Qkj6nOGBnCki6njsD3IxXC8vJyXjwXJP8qZ5OM5I8fOc8Ckj4Q9MgknTok2bs7hTzq" +
            "PORaB0oJr3zRMnBD0srvf9AziadDk8aW4T9QyWB9npFxVAetCBIc5ZG86tpcmqg7XX369OnqK7e0SbImo++4SkLo+ulP32iXBhT9" +
            "y/p1UmJJsWsM08lIIJl2iHOUSVKVpqRLyb9eVWQuUj4G0aeSQNJdSdLJCVA6OY21l0haqkn2NKomR3m6I5LqOs/tmze1SALKH3Tq" +
            "dto+U4zcfXvKJZjXcXRIJusV3KZ8kk9Gsk+Tj19XNmLRP+I7BUkIeL75Rj/JTzsnyViyIvp2IhkRHZ+SkS9A/qICzj1JMp08XyHP" +
            "TXaFpFOHJMlRHs9jzTzalVcd83rrljLcuSGtdPnhh05rBFIH7Gf6lLFjkPwKkGS+oaUI5UhR3vHG64pUUoD8ThjX69U/qVH+XVsn" +
            "T5zogCSDuXcvmNc1c6dMCYzYgSTPnD2mThs7L6aKz8rU9lSPVuIUQcVFeUhLUapr+seP59z9OEl3ZxKqwY6yk9oHtEkm19aeBJKn" +
            "9RXRtayrsu9DQZJQ/tARSUX19YfjenSxA5B7+A1LecodvHwWKy/vQ0XlXE3yWsvVLpBUNzHroESSU6dODVyP6WT+MaVSdpLzS1JG" +
            "78p0/aKsjSqSKpX8B5cfz1HEAyg91STJUwLJZ9QkTVhtoKjopD7zqiZ5W5ckauIN1QSrFkcwsDLJm6dcOsCozj1AG/PyGEn1Dl6O" +
            "8kRR0S3FGQjF1Bzk1WtgXBUklY0Dv4zk9N+SpI5d5ckkkvzrxb/qeklG8i2QLpBk+0LJUeYWCU+pE7tKC+2/uyV+cpKLVCglCFvt" +
            "0nHjwPdf/dCSF6RfH/UY1z3JygsHlCDBxJ6+zZ0kLuuhBcLctl4FN/mTNkn1kPrHPH79uCOSe/fGx+yImDt76nJWQFf5yQ5dYgmL" +
            "gcrK0DMyH1lWVq4XIvOQ0oSWFLkqUpCmph/PuQYgSU8FSZCxDg68PmCpIon3sxZdrS2SY54OSd66rSZ5U03yW6zu3OiU5Pdf3a3W" +
            "p5TJer1kJyRPHPlQDABqg8Qc5KefOjCvyipPZySxNBCxeO7cNTtidqel54ubIDokqXSQjKSOTdVDEhSSecmLuiqJJD8ikt5dIWmC" +
            "25b69wyuvVpNJKu1SV4T178wJylQ6if5LbHslCRW6rTVUW+wk8ejVm2ORVzyrt6RSJKX/OeXzLYCSTCuSpSq6FWNsuOQB4JXIhkD" +
            "AQ/o5JljnUesZR2R5OjIIwqSn3Chu3wv4lVaF9VHzATyR0knfTw9paBHiyRdJgK/fkck+/bRKMyrHj/JSN5o6Yzkt9Ieu291GtG/" +
            "lR9+mRsk85MMa3CHQas2SgGy6Pg1XjrHXWhCJ2kPzbVrp7tM8uMOSWIJHe/a4iRxivysjjHlSQZyU5Es0yqTyyQVHPEs60KFzhHz" +
            "10qSfw7w83tr5syZb6pI2tlJJGn5GXOSQNLYrMdJpXnVLQ0QSrrp8ZZ0Fkg4lWuYpTV2337L4x8dkl/9cCUouQspJI94OiZ54kg1" +
            "N6588gji1i+/JJW8eh0i1w5JXmIZpYKmPvN6FMs8RHI9ppMZYFz11ODU5Te9BXIdk6oFUmyJ0CX5j6Yff/zx3Ouz/Px8gORMJElZ" +
            "pbp3QGFdaVf6U2Bea0/nCaVs1M0o+V6eTkkqBDeWyf7yWwXJq11gqANSWx+BZNG1OzeVtlVWycbr1X9Xk1TnIYjzk0v3MLColDER" +
            "yznJg8dIIz9SBKqCnopYKb1JDvL8uTKWZ1BtVYcjqaQyA6n7WhHvAMcfWz95/Z0Q0MoZM4R9xZqdExbsZJKGv/udoaGhiakpkPz9" +
            "U793qb1ae1xEr+rglZNsuY3/3WbbHCWU2vu0ZbXU6y+//epOtUsys6xdVUZ5Ub2M8URR7Z2bKi8pbiBG38CMayckP/3k4y6TjBEk" +
            "RfVUn+qBPT1HbyisBEAkyxUkzytcJG5RwjIdgqxU1+kUIH9sPaefpL2CpKEJbczq26/f73E21sIUJ7bAvFKdp1GPo7zFltszlAyj" +
            "cjH697JZlTVTbyP63epfoo36Yh2yrUwj2T9BrgnQPbG1zLhqk9Rbsvu4w6wyA0gGzgOSH+wFN8kIfkRlcIaU+CkCU0axDGNVFq9y" +
            "iOWCpI4gRjCulZXKqoCIWhnJj2aGIEmqDSBK5inl0xAbNUmQQb/D7XW5SvOqhbKFk7zVAckbKoBi7ev3X+kmlHdPd4BPVxtljEUq" +
            "21pU1HL7JlfIGzcUKchV+O8ai1x/+kl/cUAXJbE81hlJUkkGjHaucKvKFFBZxCFs4mOnKCtILuKlzJfV5Z0mCeSPPx7zDA0JCUGU" +
            "+klyneyjIPn7Z4HgcZGIqA62rl+Xr25uoavK9ZBU+UnVXm1tlF/cvHu8CyZVm6RKjiucJJu0/lJc747G9Sddklwt9aeVwPGYfp1c" +
            "oCBZek72jeyT8nJBslyLno58ouUfGUmhkDLJhn8oOP7YmuH33j1IQpzTpy+YVfPf93sKxNxiqHERxTwnT1frU0oBsuUW3Tnx/zd3" +
            "7nFV1fne7x+f80p9wguJ5EvgQeKAxxHF0BlM02N5OnmjOkZ5dLRJTVPpYmEebBBtSCTx9miZV0TTLiZmCSJmOWCFNzYmoqQpMEpT" +
            "TuhowWSd53v5Xddae7Odzjmv5xtu9l57o7befr6333f9lo6UHneekDjV7snfqmKTUf5w8dnCIEEWujGWlJQUX/xBrsdwBXLpnOQI" +
            "zrXmjAfIgCTLBUmLJ8TJ5fPTZi16LX8rkZSri7RsLGsLoPfZIb/4DmuEJkzMc7gdgCS/MIc+6ptMRTY3r34+O8NB0spde93SKZQ3" +
            "QcNr1ZFkeEznJ8C9cvbqEuWla9cts3Yk90fSxipJYu/gqx+Kng2Go6dbRZBnfhQzJ0qR50S2g/mO769emlQsJcryciPtKSvbgyD3" +
            "7DXLECD5VJqLpNDgIfajHvgOe4mRMxztVY9aJEmQgLKh3hAkkLy6LDs7M8MgOUaQVLM8t4RqkuFEMrzHbSVnuKR0RUpDkoFJXhZ3" +
            "aWqF51ffX3y2dTUWernVEiRZIn2rINl4ziR5xvc3b5QukuUWyT2tkTRbb5+reHjYTfKw/K41eZjNRfKYQZIVaYC82lK/IKd1knoH" +
            "NLY+oc+SKEu8RGlxFJcOf/ed6w5NQBJRNgZAyeHzh9JnC/0jtB3rLgsk/P32llw39tXHO+9dunRO3oK79qLvT94kbZBQUlogyzBW" +
            "7jHcK642g3dNX0qpK+Wu1lLj50z1M7rd+WERJS2G8KAx0rfPZeFRIXZXPmZNCjTUN1ggm1uOZgLJzIyMmZNEFUIkjemPWJtkVBR8" +
            "RUbhjdKKGaXjPgXXvUhqTV4z3GtgUQo7C6JsnaINkR0r2t5SubKmfavkCLmrIckAJCst7wqcysvlpeYmyfT5y4Hk20jyjxwZWZEq" +
            "OH72GXEzSB62TarwyBH1zHCtRv0hOnSGa21u+eD3uYLkJLGwBYJsjWR0fKd1ss8DKDXJby5dd5L83iLpvnFaazxRlIG8aqEDoQOl" +
            "T0xLS0kCyVppfiVpk8SEpyIgyd1AcgWS3GB410O6G/6ZDIpIS5L8XPOTHtXi5ySJgjwpPGt9gx0jm5tbrq7MyXaTTLRIyv0lw5lk" +
            "ZGRUfHxUHBcinPQY9/O57mHeofLrIO3s99d3thIfPWKksOKaH1TzniV57pwCCZL01qQEKVHiudYk+QHKSgyYDBMD5SvzSZO7RT1J" +
            "XRorMz1M46qYjB7WICvM2HhE2VHTIEAaQRJBNjlBNrd8kZmLGQ8ESoqT6Fr1pXeiCjH3l2SSsbG9bi8EUe4sApKVEiXfwTBokkGz" +
            "/EruWV7o3ZoLoEiuQbjhK0GesyT5Ny9VnrLLEJuk4LkHvaiSpYNk2SHvckPgohJRYzQTVTfLY2hVVVVqH6X6eitrbSaQLVsFyZkG" +
            "ycQAJKOAZAwINb7nv/rO+IrsSsSPJK+b9/01UDZ6o/zKdeS7H4s8QRbvCuxZwSop4YE/ipo7eIthBbIWEley1gNlhURZpl0s+1mq" +
            "SERrYP78FRtxAP0TeZmjzExZjUJ2SniHj7iNvKopxyoqPUiP1XK7QUdDgOxGfVZetiYJ2Y5dSnqS7BZ1Z2xsTP/uhSJSEkqxJHLd" +
            "n3mL8nJwJL/68aJHpMShjl3+GQpJEsg/8z3wLN9aWwuS9IPylDN5FbI5VGa7WJPk+leIJGiyTA7dEMkK/nZYolM+9LC3BG2SnK/i" +
            "PXy/4JsQgCBVstMsOYIk3879O0jeCSRj+/f810oUZRElPYwyAMnr3u41SAf77Y8Xd+5srSvnAbKk9Bopkm5n2OgAeab0r8xRonQ7" +
            "V919raiwPawkubdMBEog+fLLK/LzdzPJQyoOyrKiwkuDOlX1JnnsC+FVVWcHXasiyRBbWppb6l5dtSRHdgbGciVplpJGxqNJgsX2" +
            "6tWnf9Q6H4iySOSv6F/dbQEjiQ1ak94or/t2risslk61tfAo7cz3f/nuMt24HVmaHGtrS4Ukdaj8UwCWFa5YSYqkhg+yzF//yqJF" +
            "KzhMmiRlNNS6U703j9xG6LCqCu/cK4boFEd2rfWqRdesSLY0v79qTV5uLkpyrBZkL8vcJCMiIoBk34Re/1riI1EWS1Fe+sY/Sl2H" +
            "ODQZHM6vvvvhOuXK3v1Vo6djSfIbuuM3hcc/W9nOmdqa0r8ps0lCrXbKgVKlJYYonSSXI0mUZNmhikMVstbHyKha4E7N+QVZhVe6" +
            "Vtkcz4tcxwZJJG8cXbt2zarcHJSkIGl7Vouk2piwZ2w8HE9ISIhY5/Nh+ir8a2CS112tAbFOGWSP4OxX3/14HeMyjZXvKvQQowtk" +
            "8ZnvG79mpypMgYQY/ycXyb8qkgZLPySFJilSooPN37h86aKNW4lkxWGzWcMtcFrKUNmoFz7zGZKUa1gI8jxaXT2vYjVddUjyRlPB" +
            "NkAJgTJj/BjROXeCNLyrm+RAEuXOIhkqL1661CrJYMqQxkZvsF/98KOvsNhPtupHko1fC5BnzznSHd9PbpJ/bZWkhElqLLdJLl8O" +
            "JLE2MbunR8XQhgXwmKdDdTD1EKS5rkwYRZg8sOPNgjWrgOTM8WNbJylYxsYAyVgkOTAp5hUUJZ5czF9rLsqRgaAzHjU9EFzj7usf" +
            "fixpreww7eJ3pEiCWGtyREn+7SdvlA0N+OtUgx0oq5wkMY21NJm/YvlydK6fSJIuD+qW4hdOkvgRcqumZz1/njOdeqNDZ7jWlpbD" +
            "H364bTN418zMmePHiJE6l3Ml7xoWFqkUCUEyFkD2SkwaOmjQr4t9vuKdomnnq73oWGkOojkQfNKDjvjbH88UBoexshJAfs+uFS/G" +
            "rK01sx30rT/9ZKC0RCnG1RTKqhNwbh2ipJadKkRIk+vXr89/X0kSU9UKV6uGYB4zD1jvQuVIO19pjGpjOiJpLUcqkscPfrijYM2a" +
            "3JzsDEhciaSxR5Y/khFEElxrYlLS4PvufabS56PSrkS410tBkLz895L89tvvgyQJHCsJJPnWs2e/tEhCuuP76WcTpUmyoTWSFQbJ" +
            "cr8k3aHQSbLqGLfhHCStTEcosk5wtEBS+dHSfPzggR0FlPBkTwKSYwKRDI+UJCPiSZAJA3FD2HsGj7yrEPzrOiwqFUq6pagT4nW/" +
            "IE2WjSpC+gmVf/netys43+q7eP2HRhOkpUjwrT//bKK0vKsnSZslTjHqFBZJbs1HkjJMuhMZwnjsi2MSJ+1WdkwZvpA9ALOEPC8G" +
            "6OqN6uOq4Vhbrhz/9OCObQgyF6KkuFDLH8nIyLBItG6gyOg4THd6D0C7e8jQe4di0rNOirL2onOU51rgOGlpstWV52//8k1pUCB9" +
            "l3788TuRtJ51gawB3/qfPwuUP/mTZIMRJ22SYngRUB4SPTsguSt/44r1XIRUUNCrUqbabuI18VLvcIpqCtFVQcrio8kWJFrTsU8P" +
            "fogg86AEwfbO+DFBkIxykhw6dNhdr1RC0oOhUlYitoO91pp7vQnX+u3Xf7kUVLrz1x9/uNxogTxtCvKMr/Ln/9Qof7LKkAYvkidc" +
            "mmQni8IUHbtduyTJQxVHPUgeZZLHXCSZoIuknPHANqusPhydnZYbzReOK5DZQHJ8MCR7RkbGxsf3iOvd+x979UKOyYOGDB163/3C" +
            "v/J4Vk3txYvmNQUEkDAGSHkuB4eRSNYWtp6yll7/8S9fmyC/PF17+vRpCbLmzJl9V2/cYJZOVf7JI06if62q8mJZBiRV79UmKeWn" +
            "YApUFkm72HByFHOQSpBOkDdarhDItxBkbnbGbAI5noYF/FQhqMfouJio+PjeaPF9E5MHJCcPGjFkyPB/vn/YA5i/SpRnLipVMspr" +
            "EqUnSdqc8M/cF/VXRZqzIN/VtE7Sd/07cNRiAYsc62kyAlmDIEtP3GhxoWSWV68qkHUKZHWVYY5gKQsRbPKsVySPukhWebhP/0YV" +
            "pKg9GqQgm5wduiYGuZkqyQxjZBmTHkePJ1aTjO4RH8cke/dN7Ntv4KARg4HksGGjhz3j41BprokolNe8UDoiJV8A3Wq6g2XI/lZr" +
            "yNJv/vI1u9azpEcBUvjXMzUQJEuuwLm4gSzdwdJLktV+QKIqRR2yV5H8RJPUXhQbqDdJ8vx5WUNarlXHyCsXAOSBHVtYkdkzZ9ok" +
            "HX1XTTIyOiKCSA7o379fYmK/gQMHDx42bPjolJTUB6hpV2igNK/0YWuNpLhNzNeapZdGv23c10rxUVlS+x3/+DnB0VQkgfSV1F+5" +
            "cgXOBqDULCXKq+7ctToASeoRgDDLkaThXY+aEmRNBsNPe9bzdQ5JmoMeKEjwrEcESCg/MoEjDWIZJJMcJKOimGREj/geSLJ/3wF9" +
            "geQgiJIjR4wclfJg6uQR4F9LCwv18tYlN0r/JNV9DpUaGw2zi5BzTNCPHMm3fkO/AZUeXypFMskaDJI1+05daUKUHrIkklcbnP4V" +
            "CZ7wRnlIuliaGsAqBPvnVVU350y1Ek9Wq8uw6rlfbl0wIF1rMwkS68g1a1CQmTPlph9jjCsn1QYDctvlW6IjuwHJ+HiKkz3/6VdJ" +
            "AwcMGvSbIaNGjhgxCjQ5ecIzQLBEVSLyOrxv/LG8bLEMTNJCebm2sKQ4AMYSkOTlr0VjBzgKijU1NYSSbjxUWtl0AU4NyRJR/uzw" +
            "sH+6qlCeqqtzadJDltgjIJIbmWR5RcXNkzwpxYgceQpSFx9Njr4OcgTPykkrrklyrhMEyehukTGaZOLgwUByyKCRI0cByJTUKVPH" +
            "gX/1FeuiUjpYP7r0Q7JRMGSejXargOzPvkAYESRIUnnW0wZIECQoEivJkvr6CwqlzRJR0hnTqqwLiiRpcrcmeZOaRK96UoLklo5Z" +
            "RKoBAcERBHkSUx3wrKvy8uSwcpAkI3vGSZJ9/mngiBFA8gEUZCrYhAnTp80qtFDWOjwsofzGm6Sxa7qtSZeTbfz6zyWBSZacuY6r" +
            "kZTqnDZA1iDIGqokS4DjBULZRCgVS0+USLK6mv1rdWskQZS7W/euJ3VA5GcM8CRWj9UQHOvrxXWRDj1eNR3rEWrQrcJUR/QDxstp" +
            "ZZukZokdulu694iJj4ev2J49e/bp03dA8q8HDRo0QpKcOm3atPSpxWcAZbHaRqKWLoQyr6i8prRp6dFIXP2ZQnq5NjDIYgB51nas" +
            "xLFGYMRsp/qCMg9ZSpSWJl0JrECokCpNAskybNZVVQVUpcIn7CStPp7nAUghR0dXR5HkTOfgjncx01m4cGHm7NnP/fa3KmnVu2Ml" +
            "Jjp3XAaS3SJi43vEAck+THLAACI5SpNMm/MM3g2mWItSzCHyndMMQ6KXxc7ahgXgqDPZyzVFAUHWXjt71tbj6Y/QBEhQ5L6q+gsO" +
            "lM0uWRqq9CZZxRAVUsxdMVDm7xIg2VPaJKurq8UDvXny5EkFEklWn6/WXlWTdExCculBjnXNqiULF87LeG7G45OCJ3lnVM+4uLj+" +
            "ff9RkyRFpiiSM+a88Eoloyx1ofyzhfIbJHnZhhiYpJLm5cBh8sy1s5ywGnoUIGsobfXtO2GCJCdrZT6MsqVZo5QYHe0BoUzJ8pDo" +
            "DQDJciZZVa09qCothBJF3a8kyYI8b3Js8vasV65QprNjyxrgiLMez82eMXHieHU5ehCajANFJiQAx75gyYMHQbbDJKdOBZDT09Ke" +
            "mvc0oiyV4wNnKOlXstT7LcHDZed+6Y2BTXtXn99MBwrJM5etPEcirPlIedfSSgdIoUtSpUuWpiir3XmPGTExe8XeADjX8kMI2NF2" +
            "8zDypucNkyCbDLMz1uYrTRghcS0SAmQODu1gO2Di+PGPKY5M8t6hfkhG9gCSsfFIsj82XD1Ips3JegoTWIWS6jfWpfCwHregCI6k" +
            "Euc1n/+ktQRdq+ao3KoRJ02QcOr4Sb3IfEyUP7W0KA976iZI7sYwiVL9ojowyZNKiiZJhx6t9lwzc+R+OWSsOUTyed5VwFBkECRB" +
            "lPF9+rhJgmtlknPmzEKUPg6VPhQkp//I8py4wY+A+c3fQ7Lx629K/XrW0oseIJHkfsUSQNYrjGAnTQ/rSmKVKoFjHWSV1aeqA7As" +
            "oy4PL2mhJKv9apEYIkqZ5ShBOhRpl5DN4FjPH/+Umjqr8nJysl/KyJw3+3e/U1nr8OEeiavd4Wmd5IwZzwHJF+dkTSu0UJ5BlNjv" +
            "PE26bLzkLchgQTZ+d9EvxzPfXDYwSpAfGSDPaJCS5HkzWrqSWCNWEsnqai+UmuQei2RAkBwXJULTs9Z7cxSlh+wF4ITySxkzZsyc" +
            "NMkgOXq0Ijl48MC7/JOECgS755y4MklMd9i7zkHLykrbZaCkvJ/aK6cFy0vITeCTFIPm2Nh47YynGDEMX7MDJNv+j/bvVyS5I2CQ" +
            "PEkp44XzCqXtYjnvkRlstV+UAmZ5efke9q6HAmvyvBkgeUudemcn4Kqjxyp6Opiyrlm1KgcUmUk7QzBHJjl6NJEEjPfjVsuJiU6S" +
            "1BmIQZJxgmMgklnpu2xVKtd2mlmeo2FwBVJwPNdofjPMOvL1JS/nurPmq7NeGD9CjAokKLLBCpIn0Y4LmiqHNVHe+FuzTnvQArLE" +
            "CyqVJm2M9JNCftVmfqO0aHK86rgqUmWsn8pUJzszE3fdMTGCEUnyrPfzNVr+ScYgyV//GkcF7h402CTJUXLOvCyFsoRqEV+Naach" +
            "/znHLAmQFR/PeavwHP0nM9cznkXkPg+vKjCaIJuaLE0ySTCEecHNElG2BIuSGj2BSdbVsSOtM8R43iwgm5rqPTsBSpBy/QpJIkiL" +
            "5OjRmuS99/knGR0RDd5VaTJ5KIDUuSvmO8CSQC76w3x/KE+TMC8KloKnTfCcIOf9CU9JlhTv9+AoQe4XaasN8gJzZJLH6ZksSJot" +
            "li1/M4oRm6TNE0d6yLuic0WSddV6l3L+V1Ann0ufqikSQZNjs7Ge3HyFOX64YxtwxHWPbLrWVXFUgpSl5ODBg5MSHRdpyTgZHS1J" +
            "EsvkxGQ3yflZRHLR0kWEsrTErcoasbx0zrLGc+cUSHXEfL9RuGS3JIuLi4pK/flVE+QJPEteipTm1KVblg2GLD1EKUjuEUWIi6Sn" +
            "eVYd1lwAl5DoWLdhmxVCZAYUkZM0R6drHX4f7pid5NKjuJPoTZFcvpRRiljpwfJ0rZywQTsXnLkkWVxcWFRcWlMbCCT++fBXIZD1" +
            "gUgelz72isESUd5ovmq62OBJ8mdbw9jg7gOYk3McIQ/uwClIVOR/Dck4RbLvIF2FPDJh6iwwIAkGIIHkq0vXI8PSfaVSlr79bmVy" +
            "n/tLmyWj5WMOzo01NsbiItypovZLT6cqQSJKG6RMWx0giSV/wkbJsnSJsto52oPTkqoxUE3eNDBIa9LKmeeYgoQAuQ0yHVr3yMak" +
            "deYkm6PaYPn+e3EDe753umPuQ9xzm+JkD02SktdBFsnp09MBJJFctHjF8vUlJEuF0kg+tDJP135JLL88a4HU9iV9CaznSg2KuB32" +
            "/lqC6ClG4Vp99Lc4RSBFmPTHkVgeP28tkXh6WCOVEc10qclyKckqWp+qq/MgKZasaPLR3QWwKg8pSO6W5+XRGGTGpJkzx9tJq4qP" +
            "kqTX2Ie8d3pgkpNnkSoVyaUrVqxQKOlkoiotlBooqOpLhnZOtL8Vxy81UjxcqinipgNFHznN5ugTVlpHGI32jhfJY3a81FmsQnnV" +
            "WVkySbGChWPMZUwS06FAHlU+88SoQcoISRxXrcrFKhI86/jx41snmeifZEx0dA+jomSSalVLkXz5ZfKuy1e89trGEp/F0ifPsN0N" +
            "/Yj6Bl+yOgNaLc1iFUGOA4/4jyMQRgUSykjICp0g3RCPHT8mYJ50yxJQCllK/0rfcHmkQpGsoEBZxpL0dqcKZL0/x3pVO1Y5qLNl" +
            "LTnW3BzMWe0Q+fDDkuOw++4bJm4PcvddSVa7NdYmGa0jpUFSrjRPnjXNJAmSfG3jxo17K02UPp9xmk2YH31Uo8uIACRPF5EVwldh" +
            "UW3t6YCCVCBPNChBUgcASR4/aXGkqzKOHEOSRJNrEtXA43KEWAoPS3GSHqlNV1Ut/WvZnnIc4an2R7JBg/R0rNxgZccqU9aCtWvy" +
            "QJEIEvs6Fslx40xFDpdbCyT+3SRTJ0+ePM0guRhIbgCUuyqFLB2q5Bj2ES8dSoniCw2UmAq0MqgW70SMReRZ9/uHWGq61lNNBkjR" +
            "bT2pIR45AgStjRvEW9rFtkgPa7UJqo1hAVFaMskKJkkfarAdK5N0Fh7mtZCqNwd6REEexNIDZ+fAtS7MzJhpNHYo2+FGK0P8l3s1" +
            "xkR3ssMgA5AclfrII0xymia5lDWZv3XrXp+R+NiypDRI4PzI4SlP28bH9u8s3FnEu/Ls3Ffjz6nuLy3dpwTpa6CKG0DqtSPDtRJD" +
            "b5LsZE2WNxyJT5VcASmT+SvWITbJBpukG+OVKzZIESAvXDhJgtyG7fJVeTkmyYkTJ3qQ/Jdhw5BkUqskIyKYZJzs8iiWcmxg8mQq" +
            "RIDk8uXLiSTdkHqvJUsLpQCKOIOyonU70YDjzqIa3SD3QKk8q8hZTZJGkDzmb0MVI15eMVysnfgAShpY1iRRlOUiTOqrhOrxi+eP" +
            "nW0A93YBLTdYkEYvAFewcnh3FnStE5mkmlAeYzrWoR4dOsO1hoeHKpLRcWYTnVSZyigFyfmoyeWU8eB94qHAKvE5We7zOv/7WwO5" +
            "f6ey0hovhPvQdFT2VdZd0dWHqiIJIUdGbYcPH/70yBHaYd6CaaSxjJKiZZNMYsm37imr4ixWkSRJapL1LEYPku5GwI0bzZojFJGi" +
            "+MjO/D1tK0iuFWd2xsus1eLoIOnUYyskR6SOSh3nSZJECSj3Kl/nR5bBEN3/0b5niSII01ez3x/IfYojpTpCkYYeT3qBJJLCCCh5" +
            "XcxpT+rpEK9oWYGb1hHJar8kG+qVW9Vzj159cuTIJST2AnZs20IYMdMR2woSyd/+9peRDCeSvXsbJaUYr5NjWUByOrV5yL+ye2VR" +
            "OmS5H1CWwimH074/OONouHPdunX4a91OBz1N0RTkqSZx+vS6siFI4gfEPvVrRwCnwbJZR0uz5VNVtnvPHoOkSl1tlIqkBZKDpACJ" +
            "147xcjKXHmLZIzeH9959bsbjj09Uo1fWEJ0Gmehqm9scMU6Gyzips55Bg3RRSSxnTZuenj6fcx6JMp9RimjJuY+hIOQZJM6dtIE2" +
            "3uTOSVL9VpqjSlnrjEVlDVJwbN2OYFFy3sUSZdkkc1ggWSdIVgiSdQ6STU7z6APcYEHq0mNV3ipszmUvyF4AEZJBWiTt0gPNebWk" +
            "U5BgAUkqVUL6mkYkpSg3SpK795YYKInmPstaBVnEN0ZDkPv2W0qU/yIMjlRDEso62dE5acRIT5AH/bw4IljyLKXR8mmSstxTQb0C" +
            "JimrSYWxqRWM2rHKgStIWQkkOFZQ44IFc8GzPve4RXLMcBfJRI/rXj1JdgsPj4jWJDVLJPnwOMp58E5v5F0xfX3ttdc25FP6Sij3" +
            "OFmWlu7zZ0pvliTFbSd3SoBFliBtjqRIHpCRswHHTc/qEt9BNHg0Xx7kl4YupSx/sktL6pcL9+oKk345moUHcRSCPLBj2+a1q1dS" +
            "gMzMzJw7d+4Lz7FnlbWHJch7pV91Xb5su9ZQNiDZxT/JEaI94CT5OqNkVe6xXWwrMJ1s98nbpBUJkEU7i0yOPp/pWLk9Z+erSoyH" +
            "Dx9xIrTNOsbpj9Jls+Vhr0qWdbLhg5f2WCT9gTTrR+VYKUJuI0Xm5i7MzH6JSQrX6kny3uHkWW+KZKhysCrpSVYoU0anpFAfPV2i" +
            "XMGiVCghyStXLH03zVKC1Bos9ZCj78SpBpnpIEVxPc1xM1lVeerBIM3wsUqWePLNViyLkpuwTLIpkGM1d7eyOH64A0Lk2tWrVr6a" +
            "szAzMzsjI+PFuU/PeFxgNC9YVp518N1OjrFujppkGO1m37WrVKTKX+UFIoAydcoUIsmhcgUVIhu1f8V9asrL3SyDglkq7ida5Dhs" +
            "YTQ5omdFOQLG45riZ3g/JBfGjz/++ODBAy6CHx84AG98LJXJ5WUTXXkgk9hmJUuTpLzZVWCQLUaAvCACJJQeWEOuyluCPZ3M/3gJ" +
            "75I121yN1PdYklcM2CtYlhztEIkWEgRJvB52skFymRfJMpPlTcEshXTnmWee0SjFT5ocG2yOX+B/hhg/Q5D+SAK2A26SHx4gmsTy" +
            "iGBpulhrDfpUayTdemRBYqLDARK7c2s42eHiA0g+N2G8P5LuwqN1knRftKjwrnagVC0CcrCPTJ48nUiSf8U1yo0SpWTJ+6Fqlj4J" +
            "snWYpaXFmPXs1BBNihAeFcfz56vr2LGiHI9CjQ8ulRBaGD8GRmDike1jYQfowIfCGPKnDJNYGi5WJ7FcivgjGdCxck9nCzhWUiSU" +
            "kTQdkDFvBuWskqGzPeecn7P7cy7PGtopJOSWjl35WLQqRjRN3M2FqspHJz8pQ+XLVFOKUJm/NX/r+zZLA6aS5j5Nk5avXChLS0pK" +
            "PSmiWxUFOE6U8iUZclsxCo2fOXMcyQ45fUzfBDPJUINUMNnHnrRkeaNFFyRy6I5qEAOf97qVACkTHQC5FrusuKacuxALyZcykCTe" +
            "qNfAaIBMSgqKY6gyvFnhLR3FTbVoWx4HyQFEElT5cOpkTVI00rmqVHUl3ZfB4WRtN+vH2eqPOCBWVlYyRp7klhhxYzhnbETD216D" +
            "HVAgTfvgA4HtQw/7mH0sudgmZxbLLKtPeZL0GNBxCBJBFgi/Sm0dvoFLRsZzj09UXtUimZQUrCI1yZAQJClvqBUZFeEiiTnsCF6s" +
            "nIIkRaxcTv3XDRsESsFyt2BZUVFZ6U3TJCkPkBjNj1cyxZJKkmODmCOlSxZ5f0a+vcOnJkXECF/kSx2YPniPDVg63uLjb731HhD+" +
            "2GJpRUuECf+OTqk7Jbkxmq2AG8yxSWWsYlKHRjzQMmjlQ12HZWOkPkBSMPHRIsnetWNoKDnYyPAYMD8kR1HPTpJcSq3010GVAqZC" +
            "yTAhPThBNC1EFlKXAoUM8aGkpKScMKrRYNYji/Ew3wCJ+WktfvwJcETRfQD23rvvMr333tvxHrwgI3DMkB937Hj3LTJSq/SxIouV" +
            "shTVZV21f5J2J0C2Ao5jxoqedQ1O6hDEzOzs/3geQRokxwzXJIe6B8yDJAn+9ZbQzh2Fg+2KHrZnz57x8fGAc4BmKTLYKZz0yJVK" +
            "DJYoS92DpS4BVSS0IeOJEyfK8T5rlRKRFzrxq6SIP4V78O4tr6pzjPnjdppHUY2f882q/4gABcI/Hvzkk09EbiN0ptnt2LHjrXe3" +
            "ozGzHeID7+GLd9/d/jZ82779XfKxmMoKXbKL5Wgpuj78d6kz753swigFeUGvemCmg7Os2NRBy5gtb7cs566GW5kOkgvA0Z3s6Hoy" +
            "NLRjx46CZPfoaJClmyTP2k2ZPC0tTSWw1EvnJS5MfPIlSfaxfJd3rMP27qKb5lX6KlX0A6yG/0V6hetoH2WAeOJUHZyqBluMYke/" +
            "w59/Lu7FKil+wiZS1A8+eJ8pbi/YBngQ5XYitR2KgDfffHNLwfbt77z1jqD6DpJ8UwDegWrl5EelPirzaTEaBTZJx2jHDdVjPaJ6" +
            "Omt5QZlIZsycmTHbuO6DE1Yz1flFJDsDSoqVXbt3p1EQIhmnixGgCQ72iRTspIta5GUpS2SZb5aWOo0to/u80+zE3r176cYRuGOZ" +
            "ZTgbWbju2Wde2bW3vBIh2gPhVYLi0aNVeM9GUuMfy8rw649ADwgCRjj/4tZ077/z9rvvbgOI2ws2FxQAPSC45c1tBcK2wDEgJ+C9" +
            "tf3d7e8S4DfffOvNbdspXqKTpZKEWMq2ujkcgi0e7wkdlekcp4uvcLacKw9eUEY5zpg0aeYkazZ5uGk8AumR6XhitIF2CsX7NId2" +
            "FncthAe9MBLXu/8AsWfvPcPEhNZUuVQpqhHysaq03GrkPopmmZo1LN+7e9d6sHXr1q2Xt4Fdv35j/u5yOVTBl8uYWjyK99rk2xtL" +
            "OZaRCEWNyBgxNL7//jsovW1AsKBg86ZNBZs307PNm+FXAT5Zi9+3bEG4W7YgQPj0FmHIHbC+JQPmEU59PFF6kzQc66coyLe2cU8n" +
            "L1tMeNhqdCQ6bEnuXVtjvZYiw+V9fI3ctS2RDPUmKRR5z5Ah/kguXf4qqvI1RJlvKRPO7ycCZhnvilJlzHbLI2qNyLzyTX3uqOYo" +
            "KZaxN2UNaowfvP/OOwhy8yb4DzDC1yZEWIAv0ZDkG2s3gy43C4VuMzhuEYe3vPnW9h0AE1mKcGkNFFxtMJyr27EaHHfwVQJYevzP" +
            "kuysSIKHZY494iOSmWS/fn3v4V5P6lQcSp+WLvOeRYtEcblxwwZqFJiLXXtkJstutkLiq5JQPczcyFgjPCS2WhVRkX9nwEeP77/9" +
            "9tuAER5BgZvI3iDbZBi9fOONtWCb167dhN8LCliw7Hi3rCXdwi+Mmh+Sj0UX23SFMh9dkXitQAo9Nl3gAPkhNnV4upxGrrg9N9u+" +
            "6MPqBbhmWV0lpAnSESA7YTEZ0rYt3zu9Y+fOnVGaALNrRDRHy1jc/ywhOTmZ054hQ1iWU6bOmjYtfZYKl6q4RI40FrI13wiaWpqH" +
            "yq19xMyraKrtzairjtoE2RRD4ofGPvVtMvSrmwVDSVLQlAfWoL2+5g38RVBRr2uZ5Vplm7dt2bZDs1QuFi+ENmA6OPK4lSwhsTvH" +
            "isyRszpA8neT7OUrS5CBVj0c7YAOZICwA7Z2yNq3BZKdjaKE758OGKEciYnFjewSBg4cyB1YdLHiAoNp06aJBUtJEhctZctHLHcZ" +
            "IVMGzXJRazrMuV8cSNhmWGZqkTC+vZX5vQ1/FHCA75sNZGSr9dM1q5kjPL6+evVqeLZ6NbNGciTOtZidoG16Y9Na8LKKJVWXiiXN" +
            "rDrLDtGaU44VvPYavv5KDEGKhjnNW/1ykqzBkNAOAmF7UqQk2bVrV4myK6awtOdrfO+4uPiEhATupg8ZQqqkaRC6his9Pd2oLjlc" +
            "Mkxn/qMyIF4ycXpcc79qpxCZImem8IWmGYJt2rSBwqDQ3mrD4NUmSZINMcIZVh94fRN6WqAIH3ljDXdGUcqAFVh+SCx114dQUlHS" +
            "YoqR9Cgd6wHZLRccufbI4C0gJkyYEOSyh79WAEmykyAoxAgP7doSSagmO3bo0OUOgHl7p9tvh1AZFhmD7jWmRwy1CZBk//7gZTnv" +
            "IZa0Uw9d/GOmseBiN+iASW08uzrRjXbrJmTehl5Z+VMhRY2QMW6CP44g0sPqVStXrly2bBk8wJNVb6xcbbD9v8iJ3lmlbQ0rdc0a" +
            "wXGlPAxSBR+r0liOlz8LlrY1sx6PCMdaIFavZJ5DHOlyuscee0yESIPk0KFDHMuQcNKj3FoELneEkkcFfO3Rm5IY27cVL4AkvgFa" +
            "pU/fTiTx9ulkSJJTWCQ5gJvprMqpU0GWU5mk7sWSNGU7lmBKfe425bl7d7nyuKZhvvuJAc+4f/nb76BLlbYZIOYTQ+VLQW0r4WvZ" +
            "EkUSf61cqUgSwby8JUvwKDwaLNfYJKEAXLUSYBa8JVjynDM4WeVlFVCRryJH6s1R6bEyjzMdg+Qkx0qkJjlkiKPNeueddwYgGSJ8" +
            "KZoIkG0VyZD2Iexaw8JENQIZLHUJeHmEtkcHksaVlRQvcZBglnSzFDHhawX7WVLmVuFq82Vau9uyPYEM3gZPqj5rKHEreNNNmCxv" +
            "eGMDMcQHorZy2atkywyj44BoGegRMpAlZIsXL16yJDfPFCcBFJabl7cMUW4xch+GeaXFECO1c/A6D+J4gC4RUImOWvR43t5bZ6y1" +
            "nTk51l/9ynKsUR4cw6Miw0K7hHZQQVGydJC87TZBEvgxyzB4GhEREw3/xdgkh6EqH6FNfCdPpqsrpyhlysXLFQwTo6aMnPn5Rgzd" +
            "7c/2mC8A4/v8YYEPCZKB6gHj66+/QWEPdLdSgJQkl5CTlSiXLVu1JDd3GegVqjsmmZOzJDcHXhFM+DiokEguyVsGD7mAIhfwr4F4" +
            "uU042SPiahKxXQFdcnVByFH4Vb74Km+VXr2iTGemH5L3+SEZERHhl2R7kyT4VSdJ6gxw4tMdoiYVJOGIMiI6Dv1rnDFFACnssGEp" +
            "wsdOIcMKM1021+eLzg/TZKM+O5mgmr97q+y6O3zvbk566ajKnEjeEiIY/JagROEzNTPkmJOTC4+guCWkzFdBegQvFw/BGc4lRS7I" +
            "zoZTnQMkV+bRuiFLEQ0/hp4Rj4HrfUMIUy56sTYFQ8YoGwEFtPFDrmgFMMZMzwUsFOTIkYMpZ3U3AiTJcGeqo0tH6VtNeSLJTpok" +
            "tdPDRBqLt75TDlbO3CUlUQ47iq55FiFT+1jOZZcuZZw8WwBI4Rs19QyWOisyaOVbmS8IcVO+qFLziZ82DnNEcYk0RAhqA9e5OBdf" +
            "LcHXixcsEF/w3oIFOXRkAa0xIa8lJKCcXLGAiATpylR4BkdE9lMAwpRdPHXxHo/WHhRy5AJylag7ZAVJ61fOy83HyI11aAiyl2v7" +
            "ByZp3XRZVJGhOtvhIGkosm0b1a1zkrwjnFJYB8kB/ZK4eUejsKNHj8PLRghlulyJxkuBIP9RNJcvX4ZMsRP0Glcq5HQ3GFmRcsAb" +
            "TM4oPzgErhTfsUiuoPi39NXFr9q2WFouSXPxH/6wwNPI9xFJbsLkMFDxnEmyQDH9IS8LuqM+Hs/9yPEEiZEuEaBWOS9ECpIe7TmT" +
            "pEcN6Zckl5Dt2nqnO0iyPQTJLtiwA6caRsUlwsRihO+cFomdWNyhsE+/ftS669cPl58p96H0Z1zqhAk8HELCTBdXkNCC9CJhS/ky" +
            "L2UbDa+7QXpMfIDX7EHlQf6gRogKX7ECxLh88auLCJoJcPEiPpbD0lQk52YvWJCZmY0I+cBL6PrEaScZcWjLkSj4sICcRyET/Szy" +
            "3CFGDpAhQdSzVjo6GnMBnhtABB4u9/atoZqkw7EKku07SpKdWZmsUTkTEinqkZieffqAMJHkgGQ0QEluNiVl9MMPp0qWJMx0Hvgh" +
            "eb4MlsXX7Ml+kJAohdIVOqKusMEJaPy2+jewfPnqFZTaLDMBAjK2rKwF+G1hTs4fsubNm4cQ5z799NPwK2PuXDzNDBYH+WdnvPQS" +
            "8s2UAGkleAEdyqTDgASEC0/Q+TLNgrUFBVu4+c4tPqDIMzo54jdgimhmgBxr78/qMVzup6VD61diKqADNwFCDB8rKLZpg94VahAk" +
            "GUokw7nhw5p0kKSdQ4kkZz8jRshLn2WJKRIg6WVlQvvyfLuzt9wAakkVQRFeA50GLn/I7UsNkFlIaiFY1rw5c9meJkOhzBXO9YUX" +
            "XgDXB2wXLMjIJGnmSJLSMoTh00wpzTVcfnKDVlSheZzlyOCovaqdsNokk7xuO9gayRBu57R3C5JJtmvXoVNIJ+qg44oIPGGSYWG0" +
            "/kx3poyJiYnEIR+AmZCQgDD79u076AEmOQhl+WBq6iMPT6B09oknpsxS/R/NFHhKX8tX75EtNcIpv7Yom4iXLwV4EP8WkUdduHDx" +
            "H+D8Aj14mZXFIBe8+OKLC+BF1sKsrHnpkiRwe4FgvvDCf2S+hPb8888zSQBM2Ob+HhTrIAkfAJs5k3AiKE5xV+UZdWge9QBIwNnw" +
            "MQY5SdgvIym9oiTZibvlWHq0k9Hy1ltNkm3bdYC3O8lGOi+KwE937iznJyEIx3DIZAeLG9+jMgcZ11mOhq/Ro0GcT4BNkT0DwpmO" +
            "2ZABVBrFT2K5VH5bumipNCdleAukl5W5cCHB+8PCTBTeQj7t6EjJ5syZM/eFNHySNgfQpaXNFJY2Jy0t7YUM1TxDm41b8s3EDDPD" +
            "bfIHJ03CT87moApeOCcXkbLp8j+TMc4Ww1YBMA5XrlXBjI31GPAQ8U0sXIGFaDMKylsVybYWyS5dBEl64kGSzBxTFzhHQDbLdSaS" +
            "JH9LODXT+abD1UwXqaSIxPryIj8GLBeh9hCbsMzfqxfz5ggDNE8/NY12TUyb+ZTTiBplIvACED1F3+DJbLeZOMZPmkTH0NGSXjNl" +
            "WM3O0D8x0/oRs1fuuNbcMT8X67nswSTl4FxIiAdITZLrybbtQiTJLgAQ/Cz8A6CnPEoQBg62O4OUHtYvSSwzR4wikuPGpYq4STCf" +
            "mCUmn9HStcOVOREh5JcmWfn9FXwQosuinYPnvZj1+yx8zQc1ybTpRBIY/e6p6dOnA6xp0yYAO5bKbM5EiOD430o/OAllN1vK8Lnn" +
            "Zs6c6SCJL/AhQ3pddLlCurOVfMWPTHzkkUfkTldirytFUukxEEnVNjXXkr1I3mqRpEPKu4Z0CoWQ2hlVKdJZ/l2jIqUJVZoTWwPV" +
            "RdDiOuiUJ1JSHwWSKeOmTOFWECszDbtB6WkufdpaNVywYImM5zw9B34USCGo9PR5WZlZ8+E1HxQ2Ddjh9ddpT01/HAA+/viE8RPG" +
            "T5wwUelEJJSWdhQmZQzakJb1WcFe03MERtqOhcU42tiJ3qg9/DtWViRhtCfM7Y6OzF3btCHHqkmKxS5sEuBjSHsmqYvLMHXFQaS6" +
            "6sDjyi59WfsDD1BCi1fs8RMzdqaZxSflRPAo3pvzokKanp6FqgXvSa8Q1DTamp0tbfoM8Qzp4Ybt8P3JJ6fDJ6ZPf/LJJ4HkRCAp" +
            "XJyAIVbtxweyf5+Iy09mkBtOvwNu0ukA6zDZVX3sscfG8Jae9v4dXq0Az4Q1vIsxkxzij2SbNn5JhtATIhkaKtwtkwwTEZOkGU2z" +
            "6ppk374eJEdRRy9l1INUb6ZM0Z52loAKaERvSMdT0lj6NCIJnnPuHIiH8+ZoiAZJp02fAe89OfnBVHic/tvHJj/6xLiJ4x5+8KGH" +
            "Hhr70EMPjqUFwvGI6N//PSiStIwoSfJcKuPxj1KTHMsfHQ0h56ZI8pm+444uXQKSbKsVqUkaNaaIoPxjEDA7kkqBZXcqL8PCtCwj" +
            "Y7Qs+/LtuAY4YqdwtnJxOhWSoZRxqZMB2jiGygUo8sMsSbwWesPN15XLJJuaigNhXLdqnORNp4lNF2jjhbFjkd3YsY8++ij8mQ+O" +
            "eeQROKcPPohE6eGhh/7t3/7NWpQY621jnF0ZYzJV/YxeOpY/Yv8k0DMxmhHSc5Q1TDVnXAGyfVsPknaPxxItzxNIkh0wfcUrR7ro" +
            "kVjRxTM2DAGSrE51sV6yCXNUCvlaIEk3mZ08eVyKkCiTTE194gnsxj+KJ19wAkLgLKczMzyUmiLXRXlxlI5NFTaBII4lksQNHx56" +
            "CP64MbykO3LkSDiID2CMT59tAcKm4NjZiLZSwauMGYq8p45c/R/jMlOJ4ofdeY7HSmSXLh1IPjwf0CkASFOP+Moi2daTJLrZ0Jsh" +
            "qWWZTCh/88ADQ0akQFr7RMoo4JX6cGrquHHjHk6dMJWUKUmCXDA7UopjYOIxxSL5CAfflJQHH3oUfuwx466pkGMQSXx6//3DRkok" +
            "999//8iRKE5APObBMcNdJP/FqSfXrnFoTpTig4FJJso8p1WS4Fblwj8oskNoiF/X6ibZ9lZyqu3aGYslaPTv4DYA2Fm2DKgBJHJZ" +
            "7qyrMecYldBaW07gGJeV1lLoTGGXy3DIHkwxnjMrlCx+YiTPTMMPjRw5IsU06hNCcsheTuaK6jwCudHDRosoBV8jRxKB4Tam4fLY" +
            "8HvvH+O4eZVA6NiOUwEVBAVZlxkQE13XevTyFiSpRkrScK/eemxjvrjlFiB5q0myvTRuDd3GnQL4I6h/J9IfqjSjpQmSLFC1J2Wy" +
            "ZTodApg0RAISHcGPo7DhxybDakoKyBCOq/2d4J2ReOtobXD84VEjZZo/npycyC/kabx3aJKOUrSMhOd2qMZkUBiKrO1EU3pUV2MN" +
            "wSSxo01iG+q04eIdj2vo/LQCBMcOyrnSUKv/CGmSvIUMGJoklSz5X0NHRVL8SeRkJclu3br5JYnWV7XbzdTWyIaEmS8FSWKlt5JJ" +
            "IZIgS/g+eDAeG0yviaTaVsrMFIEcuAQ3yUTXaZd7pgBJemE5RQ8SQpq9UJmWyzVM/+zNkgyRJKkq9Has/kiSKs28h+UoUHboLEw6" +
            "WZ71EUEzMpKu78KGQXR0z7i4OKvUxBatut4rmcfZB9lul+Zof6NeATniiNwG/eY34tAoQgcG1c0IAJKcNITvuDB0yD//M5/7e4Hj" +
            "EDJ9OnFSBS/2TkqkZEWe3aQkpSTjMqm7JWqzMeoFESBoZUqHm2Qa7b/i/6fdGIU8VM1BQ+Yy0zHRtLELD3WASXJT/VZzYivEYNkh" +
            "1CIJJYkmyZfpdeeYCTBj4rQ52kAD+vfHL61N6XDJ9xrudyALceTIwQP6S7iDJcnB8ALOdL9+QxDlkCH3DBk4EN5S5IbaKO/qiycz" +
            "ifTzq1/9SsERZzhRKzapV6JBkn4gCJJm6HTq9SZJhod7tVidgmydZLt2hnel1x2Ugw0Birfxi45YkNAKJpPs2hUn1rsByYgIMwGK" +
            "c4mzt2Ozn+SBA5O1VgcmJw9w2ED4AItYJE+DBgKRu4YNG3yXclq4upacDFIcmJQEn0+66667wAlop3bXXdbYmnGqlaY0MLxuwtMf" +
            "xqrTb5rb2QYy+Lz+UbdXvaOL7AQwusCdAEVSQNQk27T5X0zy1vaSZzsMnhIlKx3XVWjwDtUZBjns7bffHo4bFHTpJvaAYevRg26D" +
            "GEdUOXwCP8G1b2+uV3onJCQkk1D78yt87C+027s3IExIECQBF2Lq168Provec889/frKcw2vQWv3JN19d1JSclIScEODNxKSaK5b" +
            "vApgiVJS+EMJCX4oaADqmR+gAX8Dj1aAcKtdFEn2pVgMKqcqnlkY25halGa0CjRJ3ShQ1qkzvRJ+trNKZDkXUv11VKcmyVtQCLi9" +
            "sfLsY4nTIindMF1WBCTlNX9sffixTx9Nkr9DVEpmJapzR/rqFaz5yWn+B0lq8xhJFp23myIJyY+V8N5me2xJEsTZgVcydW+J5gxo" +
            "vECrUxLFy93jRdnZG/ej0K4WdID3bU9glPCYwI/qUO/e8XAugF+fvr3wPTzpWml0JuGtRIf2ErS+Yv1Ya2feJugw6kBHabSxrSGk" +
            "T3oMlxsN1k5+0lSDpG60OiE6SUIW296YKWgb4mFIEtwtuwNMnDkVoun17uGiw65IghpxCihOpkIxvWPgkItkb+uINEESntECdy98" +
            "hhQdJHvBGybJfwL75SS9wtp/CUkap/FLkkr5ttZwh/auwZAUMJnoP5gr0W2Fg20rHlQSq6dFOnMHCK8lgQSIysxILcyIiIjIGJ3V" +
            "RvP9veNVNqSxJeDRHvH8hkyY4EB8PJ6M+B7xxmkzUoh4+gD48Vg+eXeCebCIvTmLuim7id9KjXVYXtXqlkuQjgk6O/EJjqTVim1H" +
            "6c+ttxHJdqBHnCqh0ZJO+u/Rna1r14iI7t0jiWRkFI0+E8mYGJUIOUnqF7HxEfB+BBuT7NEjXpOMEYg8SZJqpQzijfMYLgT0/zdJ" +
            "Y1Cn3S8laYTTf/gHD18t/rGImjVUutrOsgkUziTRomiQGk2Q5HUwU6bRPaVMe0jGGFHjYuLjDZJxPRgMIIRDMRERHqeMZ7b9nj09" +
            "yB0EiKhfYvrn/fx2qua4w9jrgV1cB68Ckkm28SR5i4eZxYkm978dP40u2+wXGGkQ/F066aYvZmNYn4SHIw8+hSjQsDBu7UVHRnaP" +
            "iYrqxh44TjEEuOLSlgjDxDmAT0Pt6gXE/9kXnw73MvMiqAA/He4Y6Tc/7vV7Bv17qd0AcFHCG6N/MXpS9EvS0zxJhrRHN3tbJ5Ok" +
            "cCCKJIhV1Cjd6UKTaH4O77Nn/D+Kn5NkjKpuJEnHKWuFpNp/6OZIev3YfwtJ0TTv8N9Isr0/mBZJ4+8gVdkllCpN3nuia7jYugBb" +
            "Qd3D4D/cwiCiOwm0m/C1OBYd1j0mkv0upUzKNTPzSHyFJOX/vj4/bgVGObas+Z83b4ShLjNy1w5eq1dtgnWrN6NJO/a2l38u5EJS" +
            "mbd11mYtaMoVzTDcFw+M/7+6U/MdLVJcfhvGOZP4pj/pPhvBnM1Q//bLUekRNffmY+pflHXE+IOtnL+LUYS0bcVa4XjL/wPQdoVg" +
            "+3SYawAAAABJRU5ErkJggg==";

        // Carrega a imagem do servidor (servidor.png). Primeiro tenta
        // o recurso embutido no executável; se não achar, usa a cópia
        // em base64 acima. Retorna null só se tudo falhar, para a
        // página usar a ilustração desenhada por código.
        private static Image LoadServerImage()
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                foreach (string name in assembly.GetManifestResourceNames())
                {
                    if (!name.EndsWith("servidor.png",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using (Stream stream =
                        assembly.GetManifestResourceStream(name))
                    {
                        if (stream == null)
                        {
                            continue;
                        }

                        using (Image image = Image.FromStream(stream))
                        {
                            // Cópia em memória, para poder fechar o stream.
                            return new Bitmap(image);
                        }
                    }
                }
            }
            catch
            {
                // Sem recurso embutido: cai para a cópia em base64.
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(ServerImageBase64);
                using (MemoryStream stream = new MemoryStream(bytes))
                using (Image image = Image.FromStream(stream))
                {
                    return new Bitmap(image);
                }
            }
            catch
            {
                return null;
            }
        }

        // Desenho vetorial simples: gabinete claro com ventoinha e um
        // globo na frente, lembrando a ilustração do original.
        private static void DrawServerIllustration(Graphics g, Rectangle area)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int cx = area.Width / 2;
            int top = 18;
            int w = 118;
            int h = 150;
            int x = cx - w / 2 + 18;

            // Sombra suave
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(28, 13, 52, 96)))
            {
                g.FillEllipse(shadow, x - 34, top + h - 8, w + 76, 22);
            }

            // Lateral do gabinete (perspectiva simples)
            Point[] side =
            {
                new Point(x + w, top + 14),
                new Point(x + w + 26, top),
                new Point(x + w + 26, top + h - 14),
                new Point(x + w, top + h)
            };
            using (SolidBrush sideBrush = new SolidBrush(Color.FromArgb(203, 216, 232)))
            {
                g.FillPolygon(sideBrush, side);
            }

            // Frente do gabinete
            Rectangle front = new Rectangle(x, top + 14, w, h - 14);
            using (LinearGradientBrush frontBrush = new LinearGradientBrush(
                front, Color.FromArgb(250, 252, 255), Color.FromArgb(219, 229, 242), 90f))
            {
                g.FillRectangle(frontBrush, front);
            }
            using (Pen border = new Pen(Color.FromArgb(168, 188, 212), 1.5f))
            {
                g.DrawRectangle(border, front);
                g.DrawPolygon(border, side);
            }

            // Baias de drive
            using (SolidBrush bay = new SolidBrush(Color.FromArgb(226, 235, 246)))
            using (Pen bayBorder = new Pen(Color.FromArgb(178, 196, 218)))
            {
                for (int i = 0; i < 2; i++)
                {
                    Rectangle bayRect = new Rectangle(x + 14, top + 30 + i * 26, w - 28, 18);
                    g.FillRectangle(bay, bayRect);
                    g.DrawRectangle(bayBorder, bayRect);
                }
            }

            // Ventoinha
            Rectangle fan = new Rectangle(x + w - 52, top + 92, 38, 38);
            using (SolidBrush fanBack = new SolidBrush(Color.FromArgb(226, 235, 246)))
            {
                g.FillEllipse(fanBack, fan);
            }
            using (Pen fanPen = new Pen(Color.FromArgb(120, 145, 175), 2f))
            {
                g.DrawEllipse(fanPen, fan);
                int fx = fan.X + fan.Width / 2;
                int fy = fan.Y + fan.Height / 2;
                for (int i = 0; i < 6; i++)
                {
                    double angle = i * Math.PI / 3.0;
                    g.DrawLine(fanPen, fx, fy,
                        fx + (int)(Math.Cos(angle) * 15),
                        fy + (int)(Math.Sin(angle) * 15));
                }
            }

            // Botão de ligar verde
            using (SolidBrush power = new SolidBrush(Success))
            {
                g.FillEllipse(power, x + 16, top + 104, 13, 13);
            }

            // Globo na frente, embaixo à esquerda
            Rectangle globe = new Rectangle(x - 38, top + h - 74, 72, 72);
            using (LinearGradientBrush globeBrush = new LinearGradientBrush(
                globe, Color.FromArgb(214, 234, 252), Color.FromArgb(140, 185, 230), 45f))
            {
                g.FillEllipse(globeBrush, globe);
            }
            using (Pen globePen = new Pen(Color.FromArgb(90, 140, 195), 1.6f))
            {
                g.DrawEllipse(globePen, globe);
                // Meridianos e paralelos
                g.DrawEllipse(globePen,
                    globe.X + globe.Width / 4, globe.Y,
                    globe.Width / 2, globe.Height);
                g.DrawLine(globePen, globe.X, globe.Y + globe.Height / 2,
                    globe.X + globe.Width, globe.Y + globe.Height / 2);
                g.DrawArc(globePen,
                    globe.X + 6, globe.Y + globe.Height / 5,
                    globe.Width - 12, globe.Height / 3, 15, 150);
                g.DrawArc(globePen,
                    globe.X + 6, globe.Y + globe.Height / 2,
                    globe.Width - 12, globe.Height / 3, 15, 150);
            }
        }

        // ---------------- Páginas Apache / Mysql ----------------

        private Panel BuildServerPage(string name, bool isApache)
        {
            Panel page = new Panel();

            Label title = new Label
            {
                Text = name,
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = DarkText,
                AutoSize = true,
                Location = new Point(24, 22)
            };
            page.Controls.Add(title);

            Label status = new Label
            {
                Text = "●  Parado",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(124, 30),
                Location = new Point(24, 66),
                BackColor = Color.FromArgb(255, 235, 238),
                ForeColor = Danger
            };
            page.Controls.Add(status);

            Label port = new Label
            {
                AutoSize = true,
                Location = new Point(24, 110),
                Font = new Font("Segoe UI", 11f),
                ForeColor = DarkText
            };
            page.Controls.Add(port);

            Button start = MakeButton("▶  Iniciar", 24, 148, 140, Success, Color.White);
            page.Controls.Add(start);

            Button stop = MakeButton("■  Parar", 176, 148, 140, Color.White, Danger);
            stop.FlatAppearance.BorderColor = Danger;
            page.Controls.Add(stop);

            Button restart = MakeButton("↻  Reiniciar", 328, 148, 140,
                NavyButton, Color.White);
            page.Controls.Add(restart);

            Label note = new Label
            {
                AutoSize = true,
                Location = new Point(24, 204),
                ForeColor = MutedText,
                Text = isApache
                    ? "Erros do Apache ficam em apache2\\logs\\error.log."
                    : "Login: usuário root  •  senha usbw\n" +
                      "Erros do MySQL ficam nos arquivos .err em mysql\\data."
            };
            page.Controls.Add(note);

            if (isApache)
            {
                _apacheStatus = status;
                _apachePortLabel = port;
                _apacheStart = start;
                _apacheStop = stop;
                _apacheRestart = restart;
                start.Click += async delegate
                {
                    await StartServerAsync(_apache, _config.ApachePort);
                };
                stop.Click += async delegate { await StopServerAsync(_apache); };
                restart.Click += async delegate
                {
                    await RestartServerAsync(_apache, _config.ApachePort);
                };
            }
            else
            {
                _mysqlStatus = status;
                _mysqlPortLabel = port;
                _mysqlStart = start;
                _mysqlStop = stop;
                _mysqlRestart = restart;
                start.Click += async delegate
                {
                    await StartServerAsync(_mysql, _config.MysqlPort);
                };
                stop.Click += async delegate { await StopServerAsync(_mysql); };
                restart.Click += async delegate
                {
                    await RestartServerAsync(_mysql, _config.MysqlPort);
                };
            }

            return page;
        }

        // ---------------- Página Configurações ----------------

        private Panel BuildConfigPage()
        {
            Panel page = new Panel();

            Label title = new Label
            {
                Text = "Configurações",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = DarkText,
                AutoSize = true,
                Location = new Point(24, 22)
            };
            page.Controls.Add(title);

            page.Controls.Add(MakeFieldLabel("Porta do Apache", 72));
            _apachePortInput = MakePortInput(72);
            page.Controls.Add(_apachePortInput);

            page.Controls.Add(MakeFieldLabel("Porta do MySQL", 112));
            _mysqlPortInput = MakePortInput(112);
            page.Controls.Add(_mysqlPortInput);

            page.Controls.Add(MakeFieldLabel("Pasta raiz (root)", 152));
            _rootDirInput = new TextBox
            {
                Location = new Point(190, 152),
                Size = new Size(196, 26),
                Font = new Font("Segoe UI", 10f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            page.Controls.Add(_rootDirInput);

            Button browse = MakeButton("Procurar...", 394, 150, 86, NavyButton, Color.White);
            browse.Height = 30;
            browse.Font = new Font("Segoe UI", 9.5f);
            browse.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            browse.Click += delegate
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Escolha a pasta raiz do site (root)";
                    if (Directory.Exists(_rootDirInput.Text))
                        dialog.SelectedPath = _rootDirInput.Text;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        _rootDirInput.Text = dialog.SelectedPath;
                }
            };
            page.Controls.Add(browse);

            // As duas opções do programa original, gravadas nas chaves
            // "local" e "hide" da seção [algemeen] do ini.
            _openBrowserCheck = MakeCheckBox("Abrir navegador ao iniciar", 192);
            _openBrowserCheck.Checked = _config.OpenBrowserOnStart;
            page.Controls.Add(_openBrowserCheck);

            _hideOnStartCheck = MakeCheckBox("Ocultar USBWebserver ao iniciar", 220);
            _hideOnStartCheck.Checked = _config.HideOnStart;
            page.Controls.Add(_hideOnStartCheck);

            Button save = MakeButton("Salvar", 190, 252, 140, Success, Color.White);
            save.Click += delegate { SaveSettings(); };
            page.Controls.Add(save);

            Label note = new Label
            {
                Text = "As mudanças são gravadas em settings\\usbwebserver.ini e\n" +
                       "valem na próxima inicialização dos servidores.",
                AutoSize = true,
                Location = new Point(24, 302),
                ForeColor = MutedText
            };
            page.Controls.Add(note);

            return page;
        }

        private static Label MakeFieldLabel(string text, int y)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Location = new Point(24, y + 3),
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = DarkText
            };
        }

        private static NumericUpDown MakePortInput(int y)
        {
            return new NumericUpDown
            {
                Location = new Point(190, y),
                Size = new Size(110, 26),
                Font = new Font("Segoe UI", 10.5f),
                Minimum = 1,
                Maximum = 65535,
                ThousandsSeparator = false
            };
        }

        private static CheckBox MakeCheckBox(string text, int y)
        {
            return new CheckBox
            {
                Text = text,
                AutoSize = true,
                Location = new Point(190, y),
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = DarkText,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };
        }

        private void SaveSettings()
        {
            int apachePort = (int)_apachePortInput.Value;
            int mysqlPort = (int)_mysqlPortInput.Value;
            string rootDir = _rootDirInput.Text.Trim();

            if (rootDir.Length == 0)
            {
                ShowError("Informe a pasta raiz (root).");
                return;
            }
            if (!Directory.Exists(rootDir))
            {
                DialogResult answer = MessageBox.Show(
                    "A pasta raiz informada não existe:\n" + rootDir +
                    "\n\nSalvar mesmo assim?",
                    "USBWebServer", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                    return;
            }
            if (apachePort == mysqlPort)
            {
                ShowError("A porta do Apache e a do MySQL não podem ser iguais.");
                return;
            }

            bool anyRunning = _apache.IsRunning || _mysql.IsRunning;
            try
            {
                // Com servidor rodando, portas e raiz novas só valem
                // quando o lançador for aberto de novo. Com tudo parado,
                // aplica já e recria os processos. As duas opções
                // (navegador/ocultar) valem de imediato em qualquer caso.
                _config.SaveSettings(apachePort, mysqlPort, rootDir,
                    _openBrowserCheck.Checked, _hideOnStartCheck.Checked,
                    !anyRunning);
                if (!anyRunning)
                    CreateServerProcesses();
            }
            catch (Exception ex)
            {
                ShowError("Não consegui salvar as configurações.\n" + ex.Message);
                return;
            }

            Log("Configurações salvas: Apache porta " + apachePort +
                ", MySQL porta " + mysqlPort + ", raiz " + rootDir +
                ", abrir navegador ao iniciar: " +
                (_openBrowserCheck.Checked ? "sim" : "não") +
                ", ocultar ao iniciar: " +
                (_hideOnStartCheck.Checked ? "sim" : "não") + ".");
            RefreshStatus();
            MessageBox.Show(
                anyRunning
                    ? "Configurações salvas no ini. Como há servidor rodando, " +
                      "feche e abra o lançador de novo para os valores novos valerem."
                    : "Configurações salvas. Elas valem na próxima " +
                      "inicialização dos servidores.",
                "USBWebServer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------------- Página Sobre ----------------

        private Panel BuildAboutPage()
        {
            Panel page = new Panel();

            Label title = new Label
            {
                Text = "USBWebServer",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = DarkText,
                AutoSize = true,
                Location = new Point(24, 22)
            };
            page.Controls.Add(title);

            Label slogan = new Label
            {
                Text = "Seu servidor web portátil, pronto em segundos",
                Font = new Font("Segoe UI", 11f, FontStyle.Italic),
                ForeColor = SidebarBlue,
                AutoSize = true,
                Location = new Point(24, 58)
            };
            page.Controls.Add(slogan);

            Label info = new Label
            {
                AutoSize = true,
                Location = new Point(24, 96),
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = DarkText,
                Text =
                    "Servidor web portátil para Windows, com Apache, PHP,\n" +
                    "MySQL e phpMyAdmin. É só descompactar em qualquer\n" +
                    "pasta (ou pendrive), abrir e usar.\n\n" +
                    "Componentes: Apache 2.4.65  •  PHP 8.4.12\n" +
                    "MySQL 8.0.41  •  phpMyAdmin 5.2.3\n\n" +
                    "Login do MySQL / phpMyAdmin: usuário root, senha usbw.\n\n" +
                    "Baseado no projeto original USBWebserver\n" +
                    "(www.UsbWebserver.net), com componentes atualizados\n" +
                    "e este lançador novo, de código aberto."
            };
            page.Controls.Add(info);

            LinkLabel github = new LinkLabel
            {
                Text = "github.com/grimgravy/USBWebServer",
                AutoSize = true,
                Location = new Point(24, 304),
                Font = new Font("Segoe UI", 10.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            github.LinkClicked += delegate
            {
                OpenExternal("https://github.com/grimgravy/USBWebServer");
            };
            page.Controls.Add(github);

            return page;
        }

        // ---------------- Botões e ícone ----------------

        private static Button MakeNavyButton(string text, int x, int y)
        {
            Button button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(190, 36),
                Font = new Font("Segoe UI", 11f),
                BackColor = NavyButton,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor =
                Color.FromArgb(28, 84, 142);
            button.FlatAppearance.MouseDownBackColor = NavyDark;
            return button;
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
            button.FlatAppearance.BorderColor = Color.FromArgb(205, 214, 226);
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

            _trayRestartAll = new ToolStripMenuItem("Reiniciar tudo");
            _trayRestartAll.Click += async delegate { await RestartAllAsync(); };
            _trayMenu.Items.Add(_trayRestartAll);

            _trayMenu.Items.Add(new ToolStripSeparator());

            // Submenus por servidor: iniciar, parar e reiniciar cada um
            // sem precisar abrir a janela.
            ToolStripMenuItem apacheMenu = new ToolStripMenuItem("Apache");
            _trayApacheStart = new ToolStripMenuItem("Iniciar");
            _trayApacheStart.Click += async delegate
            {
                await StartServerAsync(_apache, _config.ApachePort);
            };
            _trayApacheStop = new ToolStripMenuItem("Parar");
            _trayApacheStop.Click += async delegate
            {
                await StopServerAsync(_apache);
            };
            _trayApacheRestart = new ToolStripMenuItem("Reiniciar");
            _trayApacheRestart.Click += async delegate
            {
                await RestartServerAsync(_apache, _config.ApachePort);
            };
            apacheMenu.DropDownItems.Add(_trayApacheStart);
            apacheMenu.DropDownItems.Add(_trayApacheStop);
            apacheMenu.DropDownItems.Add(_trayApacheRestart);
            _trayMenu.Items.Add(apacheMenu);

            ToolStripMenuItem mysqlMenu = new ToolStripMenuItem("MySQL");
            _trayMysqlStart = new ToolStripMenuItem("Iniciar");
            _trayMysqlStart.Click += async delegate
            {
                await StartServerAsync(_mysql, _config.MysqlPort);
            };
            _trayMysqlStop = new ToolStripMenuItem("Parar");
            _trayMysqlStop.Click += async delegate
            {
                await StopServerAsync(_mysql);
            };
            _trayMysqlRestart = new ToolStripMenuItem("Reiniciar");
            _trayMysqlRestart.Click += async delegate
            {
                await RestartServerAsync(_mysql, _config.MysqlPort);
            };
            mysqlMenu.DropDownItems.Add(_trayMysqlStart);
            mysqlMenu.DropDownItems.Add(_trayMysqlStop);
            mysqlMenu.DropDownItems.Add(_trayMysqlRestart);
            _trayMenu.Items.Add(mysqlMenu);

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

        // Com "Ocultar USBWebserver ao iniciar" ligado, a janela não
        // aparece na abertura: fica só o ícone na bandeja (os
        // servidores não sobem sozinhos por causa disso). O clique
        // duplo no ícone mostra a janela normalmente, pois depois da
        // primeira vez esta trava já foi consumida.
        protected override void SetVisibleCore(bool value)
        {
            if (_startHiddenPending && value)
            {
                _startHiddenPending = false;
                ShowInTaskbar = false;
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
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

        // "Abrir navegador ao iniciar": chamado só quando o Apache
        // acabou de subir (Iniciar ou Iniciar tudo, pela janela ou
        // pela bandeja). Se o navegador não abrir, fica só no registro.
        private void OpenBrowserOnApacheStart()
        {
            string url = LocalUrl("/");
            try
            {
                Process.Start(url);
                Log("Navegador aberto em " + url + ".");
            }
            catch (Exception ex)
            {
                Log("Não consegui abrir o navegador em " + url +
                    ": " + ex.Message);
            }
        }

        private void OpenExternal(string url)
        {
            try
            {
                Process.Start(url);
            }
            catch (Exception ex)
            {
                ShowError("Não consegui abrir o navegador.\n" + ex.Message);
            }
        }

        private void OpenRootDir()
        {
            try
            {
                if (!Directory.Exists(_config.RootDir))
                    Directory.CreateDirectory(_config.RootDir);
                Process.Start("explorer.exe", "\"" + _config.RootDir + "\"");
            }
            catch (Exception ex)
            {
                ShowError("Não consegui abrir a pasta raiz.\n" + ex.Message);
            }
        }

        // ---------------- Iniciar / parar ----------------

        private async Task StartServerAsync(ServerProcess server, int port)
        {
            // Se já estava rodando, não é uma subida nova: retorna sem
            // reabrir o navegador.
            if (_busy || server.IsRunning)
                return;

            _busy = true;
            RefreshStatus();
            try
            {
                await StartOneAsync(server, port);

                // Apache subiu agora e a opção está ligada: abre o
                // navegador uma vez. Vale para Iniciar do Apache e
                // para o Iniciar tudo (que passa por aqui), inclusive
                // pelo menu da bandeja. Reiniciar não abre de novo.
                if (server == _apache && server.IsRunning &&
                    _config.OpenBrowserOnStart)
                {
                    OpenBrowserOnApacheStart();
                }
            }
            finally
            {
                _busy = false;
                RefreshStatus();
            }
        }

        // Inicia um servidor já com _busy ligado por quem chamou
        // (iniciar, iniciar tudo ou reiniciar).
        private async Task StartOneAsync(ServerProcess server, int port)
        {
            if (server.IsRunning)
                return;

            if (IsPortInUse(port))
            {
                ShowError(
                    "A porta " + port + " já está em uso por outro programa.\n\n" +
                    "Feche o programa que está usando essa porta ou troque a porta " +
                    "em settings\\usbwebserver.ini e abra o lançador de novo.");
                return;
            }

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
                        "Veja as mensagens no registro (botão \"Registro de mensagens\"). " +
                        "Erros do Apache também ficam em apache2\\logs\\error.log " +
                        "e os do MySQL nos arquivos .err dentro de mysql\\data.");
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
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

        // Reiniciar: para (aguardando a parada completa) e sobe de novo.
        // Se já estiver parado, simplesmente inicia. Erros passam pelo
        // ShowError, que reabre a janela se ela estiver na bandeja.
        private async Task RestartServerAsync(ServerProcess server, int port)
        {
            if (_busy)
                return;

            _busy = true;
            RefreshStatus();
            try
            {
                Log("Reiniciando " + server.Name + "...");
                if (server.IsRunning)
                    await Task.Run(delegate { StopOne(server); });
                await StartOneAsync(server, port);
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

        // Reinicia os dois: para Apache e MySQL, aguarda, e sobe de novo
        // (MySQL primeiro, como no Iniciar tudo).
        private async Task RestartAllAsync()
        {
            if (_busy)
                return;

            _busy = true;
            RefreshStatus();
            try
            {
                Log("Reiniciando Apache e MySQL...");
                await Task.Run(delegate
                {
                    StopOne(_apache);
                    StopOne(_mysql);
                });
                await StartOneAsync(_mysql, _config.MysqlPort);
                await StartOneAsync(_apache, _config.ApachePort);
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
            _apachePortLabel.Text = "Porta " + _config.ApachePort;
            _mysqlPortLabel.Text = "Porta " + _config.MysqlPort;

            _geralStatus.Text =
                "Apache (porta " + _config.ApachePort + "): " +
                (_apache.IsRunning ? "rodando" : "parado") +
                "    •    MySQL (porta " + _config.MysqlPort + "): " +
                (_mysql.IsRunning ? "rodando" : "parado");

            UpdateMenuMark(_menuApacheMark, _apache.IsRunning);
            UpdateMenuMark(_menuMysqlMark, _mysql.IsRunning);

            _apacheStart.Enabled = !_busy && !_apache.IsRunning;
            _apacheStop.Enabled = !_busy && _apache.IsRunning;
            _apacheRestart.Enabled = !_busy;
            _mysqlStart.Enabled = !_busy && !_mysql.IsRunning;
            _mysqlStop.Enabled = !_busy && _mysql.IsRunning;
            _mysqlRestart.Enabled = !_busy;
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
                _trayRestartAll.Enabled = !_busy;
                _trayApacheStart.Enabled = _apacheStart.Enabled;
                _trayApacheStop.Enabled = _apacheStop.Enabled;
                _trayApacheRestart.Enabled = !_busy;
                _trayMysqlStart.Enabled = _mysqlStart.Enabled;
                _trayMysqlStop.Enabled = _mysqlStop.Enabled;
                _trayMysqlRestart.Enabled = !_busy;
            }
        }

        private static void UpdateMenuMark(Label mark, bool running)
        {
            if (mark == null)
                return;
            mark.Text = running ? "✓" : "●";
            mark.ForeColor = running
                ? Color.FromArgb(120, 230, 140)
                : Color.FromArgb(150, 170, 195);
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
            if (_logBox == null)
                return;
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
            // Mostra o registro para o erro ficar visível.
            if (_logPanel != null)
            {
                _logPanel.Visible = true;
                _logPanel.BringToFront();
            }
            // Se estava minimizado na bandeja (ex.: iniciar pelo menu
            // do ícone), reabre a janela para mostrar o erro e o registro.
            if (!Visible)
                RestoreFromTray();
            MessageBox.Show(message, "USBWebServer",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
