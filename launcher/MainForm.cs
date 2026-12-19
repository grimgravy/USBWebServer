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
            "iVBORw0KGgoAAAANSUhEUgAAAJkAAACCCAIAAADaL/21AAAQAElEQVR4AeycaXMkx7We82TW0t1YGvuQQ5G6tiU7fCOuwhHS//8V" +
            "/iLZFikNZ8Xaey25+MlKoAkOh7wDEo3uGXXyReLkdjLrvHVyqyF02IbPxQJabcPnYoEtl58Lk0ptudxy+flY4PN5kq1fbrn8fCzw" +
            "+TzJ1i+3XH4+FtjsJ3nI6LZ++RBrbXbdLZebzc9DRrfl8iHW2uy6Wy43m5+HjG7L5UOstdl1N5fL5deLOwNapWxQrQ8NMSAJglIf" +
            "RBPa2jcLW4HK1a2yTnnglQvK/xS+C6nTux5vf6dMyhFuszby1+ZymcwlIkkIQYAKWpRJUPEy+YfxB/jxyrkArPXBG++0s9LUfjFv" +
            "p5NqPJkD2t41pG1EIlZ3QbqgugBzALHLE8qRUw7CBoKH2cBRxSElC0ap+wlBlGK0WsQk4S5WISjvASw6a23btsS2Dc6q4LUKcJ8R" +
            "J9RN3bQNsC4Sjm4tGtguuC7ggoCi+1iyiADuF22IjHU2ZCT/2TC0RDZF0ozqVXDBWw95+CIIjrSHURWC+CjwaJlInmVlUfTKst/r" +
            "Rcxn1XQyn4xn49GUeLGoaUjfJsuANgZ05Oqg6Es6cp33Hv4ANd97ych5IFZVnQdelepH1guTQUKAqkiYs8G2HrTeJdjAchiYg4Ey" +
            "zIjYXGmtROJAaOgclKtysFP0B3mvb4pSmYwVuGrtvMabXds6az3U8ipQn4YdYJbJIMa3SqO+TfzRmzioe2PCFYD38KRct9Vpfdz/" +
            "tD5AA6AIpBYitxbH6LAIRNQ9BLw6z6KfDvq9Qb/fK/uZyYNXtnVXo/HNZDqezaeLasEU7KJ+ekSVdCF1scnxRnMZugBVgMXPttEX" +
            "Ha6TVjqoUVrJLUSbJIvWQGt1H8aoPBdQt75DaPBsH9AU97VK9vb2dnZ2er1enucQZq2t67aq2sViUfGrbZ1zDIOijYXe2JGlgYUQ" +
            "sCDAlCAJxIFJUOFzQli6DrKIIhALTyYcV4IPHjjvrIvo93RZ6iyDbiGwSpZlPhgUGZIx5KDZew+XbcseqZlOp7PZbD6f13VNpnOO" +
            "CnSxgeCJN2tUQSkfIhqvqraDM5UzAXK0EZPpLAcIYozSZOF+AglaKcB2JcUd15Fs3QVzF+Ja6JUoZTRgbQ0qeI/LhdipEq3ZAuVF" +
            "UfZA2evvHJz094+y/p43Ze31rPHjRTuaN4uKzbBjqAw4wTH5W29dQLizqedpIgKH47u8lf3mwVem+zcoxuLe4wARqBEWuije/nQ5" +
            "SiQiycQJZCbhF+JlHRGhmnThvoAMuuxYgV699zhl0zTMt8y6uKm1nnm3aRxbKioD3qks01rzOjAfkKFCYGaAaKXkKez8FH2oB4aA" +
            "i/jgu7BsGgKTW0R8zRXve7SRyC2dy2pLIRX9NE4VUj6y3AWNKhVtjwAgIQGu4BKKiqIYDAb7+3uHh8OjowNyyG/blgn45mZ6fT0B" +
            "V1djj6uitwO6u99PFG0sl56AsTADFrkPchIohXWQkh8Zi/xQEXkJcuUu3JfhLGWTCegugfwEJm/W2gT4rlq7aJy1d5SKUUrzYtJ2" +
            "1dhQLuEJLnn4ZEdiYzTQGpHsWB6wUDyqMJXdoiv4QSb5U8DEMlMkunWKMfk9wMAtmDbpV7pJHh9t27auG5DWb1burCiLXi8ecXb6" +
            "vUGPYTMVz6p6sagtW+TUGcqSsMp447jE1qELPDUW7ICocIJOZjW65TPmKpjratMsyiRvkUo/PpY7XlEDcQkqTuaRb60VpBaF4czS" +
            "7xdAuqCo4b21rmnsYtGw22XrpERby/0DyXndRA8VEWquGhvH5fKB5S68l0OSEqhNuGXyx7+oA7m/jFSH+D2gHKRMBJHIZUp2O7J4" +
            "ecR+JyS2KYZnbcRk+KjJC2oy3+ZFKSK1dWyUmqaNazsFK8bGcdkRcPvsmKNDtEFQTFgRopnefkAs634Sm52Ia95qSMlfiOkulco9" +
            "zsiRLiBQYQmSQLqakUH9A830ThFgjjXG4LhlWZLJqRS0LTdIFK4WerXqH65da/aoGCSowP2LxhWwiDFKK5Mg8UyolzH+sIQ2Ilol" +
            "cC3nrAeezS8qgxL1I6igErjDAxgbeFH3QVccWIFWDCACOYGB3YEBokulIMLNvqdTktYy8eKZC1bZhlnYrvaUySDp9DMENuWpUoyw" +
            "9K2lQOZHYtkEgSbEIMuUCCliSYEE7yAy3CIQA+iESMekTDEvDy07YRXRJ8+lCNa8tYx0ISU6UZKMTYH3AWDM93C/DtV+glTOvB3R" +
            "aYhV2tp56yT4BD6TZlrK3BBoQA3vPTFEJo9EJn+l+GS4FImc/TRO1kn5d7LcDykzxRjU+2hihMQo+UkIQT6IexW6RncRDkeRMZqA" +
            "4L0XUclZUw6Z1CUfOvFL5ATyV4RPhsufe34sCFIpArgvk5QupMz7cbJsYF3ucL/ovuzvqCeTJsQJfb5wZybTKjeqyHSRGd4F1wbn" +
            "vNaS6KRnmgDVhaXQpR4/+uS5TCaRzmvvy8ucJEgXMDG/U7UUY9+fxU8KaELzhCwTktzvELM1yzJ+K25r67pGwl+JQaqMgLJljLAK" +
            "fPJcisS5N5nmvnw/J+WnuHMaSSHVwcoRXoUPIpbdblNpRRNiwG6GEgTP55E2zOfNeDyeTCbQia+LqBBYnpl4JYXQBZrzm3gV+OS5" +
            "TEYRSb9jfF+O6e6HzPfQZUeLI/yCfVNRiqkpMcS3JwSX5/HjNsJ4fPP27WtwdXWBX1JZRHnvOyGODIG2q8Ynw6UOYQmj1BLiVYIO" +
            "aolYKsp8CJw+lShibZTJhBUPZLkRYZEjEqUiDd5HJpBNzoUO1zpaGwFG2Lg65a0KzrOlsXY8un7xz+/+7//56+tX389nEy590EJD" +
            "rTVxwEmVQiZzCfJXgdjfKvR+KjpFbkeaBGLpQspNoghkCEEpRZxlpigySHr37t3f/va37777bjwek4TFooh3eGpN4V+RS7njL9l8" +
            "mUQAZMpdQE6gBW6W68hl29rFfH55efny5ct//vOfb968gcs0teJ/qf5aYr2WXtfeqQis/DCK+0lkCuQ2KCHRzZPM24h1Nb+8ePfi" +
            "xYtvv/32+vqaWZaKOKW/C9RZF/5FufyguUUUoEhEiBPgCUG8q+vm5voKL3z16tXrV9/jl/gijsi8urOzc3h4uLu7a0xinBZrwL8c" +
            "l/doiszdT2L+zgNvN7ckgVEBIjlpJHf8/sU/ri7PSUKbiMA0dMLi8fHxcDhM/x6TVmvBvxqX0cjyg9f9KJmIjFkq0glPyMbopmmu" +
            "rqJHnp+fc4LkTo58Pmn1+/29vb39/f1er0dl5ltiitaFf0UusfV7dJKzJHIppExq4oU315c3NzdNvRARHBFPJR4MBqenp3gkMtuf" +
            "WKFpaLUufGJcdqYkUiIRv8Jq4j98HhUdRKsEJZ0sBOWs5YQJndPp1HllsmJ/eHjyxVfPnj2DS3x0NptRBFg+t375MEaWfrMUHtb+" +
            "gbU5NdKCryLwlLY5UMikytLIpIovvn37lhmYeRjmAZXXBb2ujh/aL6akyV3MekbqKUCPAOZYF09OTtivIuOOHEhmsxkU4rIAshkN" +
            "NYnXhU+Gy3UZCJJYDtnmwCX7VdwU/kaj0cXFBfMqrkkOnsomCGdd1yBTv58Yl2kSE0mDf4oYqoCIQGHa4BAvFgv6hkgcFKY5jZyd" +
            "nRHjsuSvC58Ml1gTYCbpiCQGJJ8AXOlAJF7I6ricWqGQ5RNPxV/xS/gmh/gJxvNzXXxKXPIM8LdEShKvFCyB+B8zLXTihfAqInCG" +
            "CzKvciDBHRkA507Ipg7yuvDJcImBpPNIhASSQCmVkiuK8TYRgUsAr7CIFy7dEdekFI6Zdefz+P9ormgYH6N2Q7j0SgGrlLWc6KRV" +
            "uZestb7hm2SWcVWmnPbdv3qL/6e7UzHmE2JLK628kAzEQSuAAPiskZ5fhE1vwLdgYpmZij4mppWIGGMQ4IwmuOMXX3xx9uzLoPSb" +
            "t+ffv3x9cXk9m1fWBdEZlamZzkvI1AdLAXl1WCeXPDDonk37GBC1qFwk1zp+JTQms9ZPJ+3N9fT87fzN68mrV6OXL29evx6fn89H" +
            "N3Y6DtNpTTOjhZZoAwjyvgfHdOzBU/dhEIlt4ZJ18csvv+SKAF/kEMLHSyZV5xwEk0wXBVprkVifYTysm8eovXYul9bVIWAFPEu5" +
            "JtjauzbYJsyni/HN5OZqdPF2fP5m9PbVdQIyOVfn08WiXcx926qmic6n0cFXf1eH+K/rOg8J0U4iXYFfdhczP/6H1ZF5laWRTyK0" +
            "YjpNd7MskM4xTSgIBlDOJEyFtWCdXGqtpPvUwJPzRmMIBDiAnuvryfm768uL69l0ASGY6eBw9/hkeHp2ePbs6OT0YHiwM9gpyp5p" +
            "G391iaeeX1xc1HWLhg44Ie1uQY4x0dOJkR8Ey6yvFMODMyhkKzsej6fTKaopgkt6guCzszPuZvHdxCVPwaOljhConOSVxnql2n9B" +
            "ufesjpFLXAUovCco26rZ2C6mi/lkvpjNbNMUmT7Y3312evzV8/3ffbX/zdfD338zJH7+5f7Z6c7xUU9rsa5higOYeDSeNK3NTR8L" +
            "GgMFPzygCN39woh+qSgRyYHk8jJesnPjg2pjDMxBJLtZpl8WUS6GyEHRffJEhJwnwA+P+gSd/aSLOOOJsDmJJXxjmEzmfOxl+dnZ" +
            "6Z+cHJ2eHuKLe/tlXohoK9opcYGNjjhtLItpXvj9Ye/k5ODs7IgtSV01b99cXJyPqsqhEcVa41JsnYL3QDlaU/AQQBjV8b+qC23b" +
            "+vjqocpxGQSF//Zv//bNN9/AIqQWRZG4pInILYUicQDkrBpr4xIrp2dDEFHTaXtxfn11OWYz0e+Xx8eHJ6c7wwPMlVHBugU0tC0b" +
            "jQhroz1FDFuk/iDb2+sNhwPWs7LsiyrnM3d5MV8sFlSjC5QT/2qICJ05htWxCFV0dHTEe3aKI/7ud7/7+uuvee3KMv6rLdzRGE1f" +
            "CMRPjNjxE3e57I71Jj2ziOqWojEBFo+ODgY7hre/rhvrrMILtXc2fjQM3vwYurXzBrSNiAyHhycnz8piZzqpUMisy7pFdxRpNrqd" +
            "j5J8ECCSQRJDJwPWWsMlXvjHP/7xq6++YjeU5waFdEQvbJH0+iy6vp7DIjMKouaNennRvnx703jHnv/02X5vIHXdzudMau1k1Iyu" +
            "bVP1q6pumtZaJk+MxrBxl4CnhrbQvqdDzkTWy9Xh0Ozv5Zmpr0f+6rpZ1IF5HPv64Dhm3s562P7jwYdNpfuD3eHBEWfK5199/eyL" +
            "59/8/r8cHBwMBgOo9V4BuFSKISnPXO4db44KvHaaycP5VslTfKPGKGo9wYsSraNH2qurK8zBJnBnb7exvmps1dqqaevWVQgtlEBk" +
            "00Id3uEcXgJCZz9i8qy1xC3HGKuMMSxdJKfz2Wg06fahSgXtgnfO/oqHhTDmenaqv+8CwmDQ+xV6Vt1kbVwGzdSUsd+5YYc/mWdl" +
            "AZfGmNlsgUfOZ4uq6193MgAAEABJREFUauq6bpoYVySaxrIA+hgQEkg4xwoKy/Hv1ZHZthYl7IOyXLNkvjtn4zle1DgnOywdT7AP" +
            "tKj3gZkTL2R15KJgd3dQFHn3Fj1Q0eqrr41Lkbyu28uryXg8zYoc6yst0+l4Mp5PJ7BQNx13UAU4dSxNkRwxstf9xNKOYyp476GT" +
            "CkWR9QYDERmNxq/fnI/Hc8g0RjLT/e9YVP1ooJ/d6RFr+MFBlkVz2TgFoO+jVTxVxTi4p+rrvX6yRdVeXl5xk1kUJc40n8/Hs2lV" +
            "u7rxrVXWBedVnE8hR8WLFfyDamghwzlnuwB/JIV1Ca6EFcs7RyNVlmXRG1ivJ+PFdBqXK8zP0kbzBwHlxuiyzAENWQuM4Vi5Rrsx" +
            "ig9jbWNqar+Yt/PKto2v6nY0no7HY2gIXid4H2IyQJNwEijLsigK7AjIYg0j5pmIkQECCCG2YmZ2ypWEou8Cl7q8GdRVvB7x10N+" +
            "eIFC4DSJ2giaihBtItbG5XS6mM4rtiRB1Gw240plVi2sd60TG+Jf+61b11jHDinvlYO9XWwKi4kzqCUJtcRkAhFx0R09AnR2HmuV" +
            "ljzvZaZgx7NYoC2IcL30MBqEdTYE76O7hy7QT9P8mj3Uwzp+eO21ccnUWlW1iDYmLpx1XUMG/mSts61nKbQ23ghAXq/X293lrk6L" +
            "RI8gB/JgMQGZHIxMcywuXcAO5BArEa2z1oXFvEanqAc/r3No9XSRc9IxjJZJQiOrzQsPfrbHeoTreZiximlxtqqr6WJRTSZ2URfk" +
            "WW1al82rsKg88y12FK0yY3ulNtp5V2nxwPsWmIAKhb95p+Z1VXtrxU3bRb2Q4Io8urBq6sl4csMFsCi+LyqRCPVxQUQYAHW9j6+H" +
            "9wow65KzaXhKLn/07GxVcRTMxFmQHT/7WDwM77R11SwqaxutxFo3moxHo9F8VivJlYjJCm2ikOZKDI1Sr2IKVWgIXqrGzucVAS/H" +
            "/GRS5LtA5c8Yel3P5tqWvQSXrXs7O8eHh2B3MMiN8cEtFrNqzm2qxdVm0/rqenw9mo4m1WRmp/O6aRyeAa0QqUVCt545+AxB64yi" +
            "um7ryrIGszGGwTzP4TLNwOt62Kfpd21c4i4gToF5zoqId3JXcHh42CsN82fTVngVTPigZvPm4vLm+9dX/3z57uWri/Or8aK2EEnz" +
            "ZKMQAjWdEh+k5p5o0daNh0hcM4R40tdab7lMtlpJzGpmJGRaaeWVt8SDXjHc2znYHezv7fSKAutXTWutqppwfTN/8270/avLF68u" +
            "zy9vqopVVcGQUixiXgyi1oJThvm8GY3ns1nVdoGhJ8ohFfnzxtr80loLW5jY+7jdTzKc7Ax6h8M9vkVQtJjX88riZIvKz2s1mbnR" +
            "eDGZNnVjXVwiIzWOFRInzfIgalG765vxzfVkyvqqFBpije6HKqATP9tobVxqJQC/kqBAkr11WcaWNTprx3Fw1ts2WC8tR37gdWvd" +
            "om6axlJBWC9D4ELHWrtYVOySrq/G86o2Om5g8chUIQSWUt4THT5bHuOD6Rit46coM8MBAfOK10Yha6NEB60URLHLtW0rBJMFbUKQ" +
            "wH2QaCXae2WtZwb13msdh47ABngymYxuJiyTwctgsJtxearZGwlEAhGBTNrGBp/pT2eMdTyb6XG7rhuP5Qulet5n2pRMnW8n6sX5" +
            "9PX1dGGDmAzHVbik5xzicgP5eVNLtQhNHTgvwnGjzcLq8UxfXIarqzYEMxgok497vbzXL4wxtvV5VrC3UsobrZxaIjj1AxhH8CpB" +
            "xVdH8QaEoLzIEvfakh8RtAJekFHluTj0Tmudaa28Z+awUYk3wZfYmPcJICTEIjpIiceI18Ylux7Dmd078QGLe+/xRbxqPB6zteE5" +
            "McnyyRHICSHaCYF1dMHa6JUxfH4S5luSdV1jPkpDxwSuyca4LMsAdxKwlXPOcpunEkkxh8xfjdApIAadEgms2Eobg36IJA48QtZN" +
            "Dzwddbqxdc1IrAC/lctfPaR+94cencO+bdChcfZ6NLq4urm+HkEqaiFY4ui8SBCmYmVhhfedoslsOhpPYbNpeQNqplauc1MrbGdM" +
            "pqVgTi0KPN63bU2rwaBPEo/BoGh4FISg7gOdKCfHR4+MnAXFUq4YP29hVxQjqiVIF5L8KHG01qMoeqiSw4PhoF9611bVnMWvbpvR" +
            "ZHJ5fTWdknSiDHZXXcAWWpNWfEAxRnjZcUSovBlNz6+mFxfj88urm/GosY3Js6LsZ3lfSYabsu7O57NFNc0L4Rtyrwe1WD86UMB3" +
            "Oygld1C/LoSATnDLk+PaQqksE22E52qaigJjzFI5yaX8uIJ+XHUfr21vpxz04irIiR7Y1lvnmtZ6h3WN1iyNWFmxx8U7tVZlrk2m" +
            "jWjBLmLqxl/cTL5/fcHGlW/XWI23vCj4yliKMm0b5rOK3dBkOqrrmdahZHkW1TY+3AXVBZjofj84Sitrir0LCKyygFfNGKO1QmBK" +
            "4H1S4vPCMDzw4G4e0mBtXGZaemW+2+cDiILL1lnDF+leL8uKPC+zLMMWwKSQqSxXRS4m0xThfbz9k2mNay4a50XrrNC5lswELa0P" +
            "84WbTGbxn4eMb6yrg2qXO9jw44CtfplOSj8IGoKu6EcaWY6tbZ1XTVNZa1kdGHB6CB4HJEZpQ/PHxdq4VMHuDvonJydcCzSc/ps4" +
            "Q3KZl8NlVmSGq9loATgFmMCIynODTG6el16ZunU2aBWyIh/QkPwQHNYJXlvruZWdTqdNU4mEuq6m00nT4D6CAwEcKMUqYPwOtHwg" +
            "OiKZXSXcTtcYU3MP/O7du5cv4x/msrZhYADFPAJIRJJcBeh+FWo/SmdWmOOj3d2dPhNr1cZ/4Mr8mWUFz5wAPVmWmUx4u5WEKBtD" +
            "kTFGaVHaZHmpgpCf5zlmYrsIQwgihkwEYpNJ3SzG4zFWbh77G3KIiyWvgyIkV6Ojt2/ffv995NI5x0a6KAqlPIMBVFsi1V8mf7ug" +
            "f7uKX6khFCrEg//RYe/5F7uFtKxvuddcxkFQVoQ8wmW5z3Jk1S/KTIey8IOBL8t6dxCGu2ZQqnJgTK6yIuf1L8s+7qt8K6FRzXf7" +
            "5fTsIDve6Q3Yith6Orq4ePvddDaxruXN8Cq0zjZetUHVTgXnJSjMgQYJ+LsyIrlRECU4v1LWeR8UMnHdMGkHF0OrTej1pChlNL74" +
            "69/+9/mrF4X43V55sLtzdnS8v7vXL3tFVvL+icjSVtKFZfJRBAb/KHp+lRJsZwKHk4OD/cOj/bIwNfsUo3hs3uUO3LEXZdHrlf3M" +
            "5MDoTIshTiCn1xtEUKvMcoOxrfMLZ+d4almWENzv9wdd2OkCEy+nWGtvv7Rwv8/QNWyJuKA8HqRUEEFgRm4dhcrBdFDMB3gSMpWL" +
            "Ime3RQ6oqmo0no3HY9QiM2x629/f56MsMTI5DCYqWvGPXrH+n1cvTonDgFnmOZ48Ox0eHAyKLHB1oIPCHwqTwU6ZQXGR67xX9BPK" +
            "vHcfWhmtRIILbIVd5d08hIVS80QhizEGBXt3oZdnylmM7mwLN0CC957TPTFQTJudz0QfiqUSi0SUMVGwlu12aFu7swNHDNadn59/" +
            "++3/e/Hixc3NDcsz5NEpRAL6ZRh5nmv4VysP+gM9PE0WMxqIpvNlJsP9/tnJ/unJruGaxjW+bbB4YfSg7IEyy/MsK/Ic9HA3zJjn" +
            "eZZlxhRi8EbXNm01b+qJ9/PCNP1ewKAJeCP2BZgVHB0d5XneVou4fNaVZZvkvY4OyVDitAmfHYWSAsYgx3uKIpeJFU4aN1fj68vR" +
            "+Zu3V+fvuLmwTbXTL784O6M7+iXu9XrGGJQE3g60rB7r4zKuTTyfV7iU8v3SHA/3vnp2enzEFQ2+UNtmFlyTm3iyxJnKXPcKM+jl" +
            "Cf0yI0mmMVYUxFfOzoKvcu12BvnBQfwLkrhisimkY1MAE8mpEVxTQ+d8Nq3r2nsvRistgZ7jgLz1DrjgnQs0hA/nHNzkuUbmjunv" +
            "f//7d999d3V1wZtxeDTkKzqOeHJyhC/SKS9bauW9V08V1salCyooetdatFYCuAYa7u1//fzo7Hh3t8/5vmH7OR9fzsfX88nVYj6e" +
            "z0bvYTa9mU7eLqYXdT0Kvi602u33jvaHZ4fH7xF53579fv9guEeM67PITSfjyXhEBekCAmzBAYA/YtwfCsvSlIVuW8+k+ubNG9vG" +
            "2/2yKA4P9k+PT/jkOuiVZV7glHik5plQ1AGt3e+VR3rlPfxcB3Gr2K2MyijF4sQhQ4rcDIfF6cnes2fDYzagpTi3mM9uZtPr0fU7" +
            "cH355vL8Fbi6eI1MzmJx5d2szP3+bolZjw6Hh8ODwyFnnV3m1aIojEF/nD+VUsmsGBpz7+70sTvck8nyOa+r2rLXCYGBGK06SGYo" +
            "ZY5sGlfXblFZzo4QiUOjHBfEF/f24pdz5L29PTxS32NRKfVekpzVYW1cpkdm38nz3j4eCUF0/UF2enbwxRcnJ6eHe3uD/iDn61Wv" +
            "nxWlzgvJcgUQyp4hc28n3x/22PyfnR4yxR3sDweD3aKIG+A8j5sOyEBpArJ3LW4HKB0O905PT+Ajz3PogVHn2I6JMbrzRVPkCPFv" +
            "AV9eXkIhgEuq0QTaiI+ODnghoj8WRaSNzRCq70B3qd+nidfGJawBrbpIZUpp/gOiesDoXr+/c3g4fPbF8ZfPT75k4j09OD0ZHh3u" +
            "gsODneOjvZPj/bPTgy+fPT89PsMROQUMIWe4P9jtF70cz4vG7ayIsDSrNvFWISXZwAbvdsrsi5PDEve1liUUuLoR5zl+tlVbSKin" +
            "N6OLN2+//w6IrU4Pdvd6GWPb2emXZdnv93l1QhAg6lY5+kHX+dNF+um6+rieTBfYreR5niyFBwB4wg/YYgD2ognIaXLDOZj04I8m" +
            "RVHQ9uN6U1gcQDZt6ZkNKp/PXr9+/Y9//OPbLvz1r399+fIlmx00093Jycnx8TECSXqhyUd29ATVNo7L5TNjX4yFySAJqnj9AaSy" +
            "LAFyAMn3uKQJDaFnqefnBOokUB+w3aIjuuM1oon37GCdtZa7BWS6Tm8SrxQyrwvcE6OByhuCjePybq25/Y2VefexL1bGiJgbQCFA" +
            "AJAHqAMealnqL2GUGpT5yeHBN199+cf/+vv/+d//23/8+//4X//x73/5y1/+/Oc//+lPf/rDH/7w/PlznJK3h34ZEm3XwuLPdbrp" +
            "XEJpGnoyHPF7SKXE1LwPch4E52jNlBuRGoagusyQkss4DWCZRIgt+bVubByXOOJ9YLhkIiY6TJZiBIAMqPBBpFYfHxutuquCIEol" +
            "cDbpjiSkFGHZI52y3SW5BKWAYRCvERvH5c/ZgilUdwGTJXSpRxt/0knviSpWSggDJMkEMEedn+uUIuqsF49mi8d6DEz2nipyAJnE" +
            "AOPeB/m/BShMSLRBCWzx3rAcEgOSST9FIMnkI99Hyl9vvHFcYqD3LEIOIJMYYNz7IP+3AIUJ0IPaX1BFtV8o3YSijeNyE1Cf3CwA" +
            "AADUSURBVIzyiY5hy+UnStwHhr3l8gNG+USztlxuBnGPMYotl49hxc3QseVyM3h4jFFsuXwMK26Gji2Xm8HDY4xiy+VjWHEzdGy5" +
            "3AweHmMUWy4fw4qboWPL5Wbw8Bij2HL5GFb8sI6nzt1y+dQWX11/Wy5XZ9un1rzl8qktvrr+tlyuzrZPrXnL5VNbfHX9bblcnW2f" +
            "WvOWy6e2+Or623K5Ots+teYtlw+z+CbX3nK5yew8bGxbLh9mr02uveVyk9l52Ni2XD7MXptce8vlJrPzsLH9fwAAAP//0ngt6QAA" +
            "AAZJREFUAwCCviiTCqmqkAAAAABJRU5ErkJggg==";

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
