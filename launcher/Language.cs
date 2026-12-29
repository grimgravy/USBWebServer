using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace USBWebServer
{
    /// <summary>
    /// Interface language, loaded from lang/&lt;name&gt;.ini next to the
    /// executable (the same files the original USBWebserver used, in
    /// the [Translation] section). The selected language is stored in
    /// the "lang" key of the [algemeen] section of
    /// settings/usbwebserver.ini. When no language is selected, or
    /// the file is missing, Portuguese is used, which is how the
    /// launcher always behaved. Keys missing from a language file
    /// fall back to English, then to the built-in Portuguese text.
    /// </summary>
    internal static class Language
    {
        private static Dictionary<string, string> _strings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string Current { get; private set; }

        // Language names found in the lang folder (file names without
        // the .ini extension), sorted for the settings selector.
        public static List<string> Available(string baseDir)
        {
            List<string> names = new List<string>();
            try
            {
                string dir = Path.Combine(baseDir, "lang");
                if (Directory.Exists(dir))
                {
                    HashSet<string> seen = new HashSet<string>(
                        StringComparer.OrdinalIgnoreCase);
                    foreach (string file in Directory.GetFiles(dir))
                    {
                        // Only real .ini files: on Windows the "*.ini"
                        // pattern also matches names like
                        // English.ini_sample (through the short file
                        // name), which listed English twice.
                        if (!string.Equals(Path.GetExtension(file), ".ini",
                                StringComparison.OrdinalIgnoreCase))
                            continue;
                        string name = Path.GetFileNameWithoutExtension(file);
                        if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                            names.Add(name);
                    }
                }
            }
            catch
            {
                // An unreadable lang folder just means no selector
                // entries; the built-in texts still work.
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        public static void Load(string baseDir, string name)
        {
            _strings = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            Current = "Portuguese";

            if (string.IsNullOrWhiteSpace(name))
                name = "Portuguese";

            string path = Path.Combine(baseDir, "lang", name.Trim() + ".ini");
            if (!File.Exists(path))
            {
                // Fall back to Portuguese when the selected file is
                // gone, so the interface never ends up blank.
                string fallback = Path.Combine(baseDir, "lang", "Portuguese.ini");
                if (!File.Exists(fallback))
                    return;
                path = fallback;
                name = "Portuguese";
            }

            try
            {
                foreach (string rawLine in ReadLines(path, name))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith(";") ||
                        line.StartsWith("#") || line.StartsWith("["))
                    {
                        continue;
                    }

                    int equals = line.IndexOf('=');
                    if (equals <= 0)
                        continue;
                    string key = line.Substring(0, equals).Trim();
                    string value = line.Substring(equals + 1).Trim();
                    if (value.Length > 0)
                        _strings[key] = value.Replace("\\n", "\n");
                }
                Current = name.Trim();
            }
            catch
            {
                _strings.Clear();
                Current = "Portuguese";
            }
        }

        // Text for a key: language file first, then the built-in
        // English text, then the built-in Portuguese text.
        public static string T(string key)
        {
            string value;
            if (_strings.TryGetValue(key, out value))
                return value;
            if (!string.Equals(Current, "Portuguese",
                    StringComparison.OrdinalIgnoreCase) &&
                English.TryGetValue(key, out value))
            {
                return value;
            }
            if (Portuguese.TryGetValue(key, out value))
                return value;
            if (English.TryGetValue(key, out value))
                return value;
            return key;
        }

        // The original language files use assorted legacy encodings
        // (Windows-1252, GBK for Chinese, Windows-1251 for Russian,
        // UTF-16 for Romanian). The files shipped now are UTF-8, but
        // old or user-added files are still read correctly.
        private static string[] ReadLines(string path, string name)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return SplitLines(Encoding.Unicode.GetString(bytes));
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return SplitLines(Encoding.BigEndianUnicode.GetString(bytes));
            if (bytes.Length >= 3 && bytes[0] == 0xEF &&
                bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return SplitLines(Encoding.UTF8.GetString(bytes));
            }

            try
            {
                UTF8Encoding strict = new UTF8Encoding(false, true);
                return SplitLines(strict.GetString(bytes));
            }
            catch (DecoderFallbackException)
            {
                return SplitLines(
                    Encoding.GetEncoding(LegacyCodePage(name)).GetString(bytes));
            }
        }

        private static string[] SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        private static int LegacyCodePage(string name)
        {
            if (string.Equals(name, "Chinese", StringComparison.OrdinalIgnoreCase))
                return 936;
            if (string.Equals(name, "Russian", StringComparison.OrdinalIgnoreCase))
                return 1251;
            if (string.Equals(name, "Turkish", StringComparison.OrdinalIgnoreCase))
                return 1254;
            if (string.Equals(name, "Hungarian", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "Magyar", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "Latvian", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "Polish", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "Romanian", StringComparison.OrdinalIgnoreCase))
            {
                return 1250;
            }
            return 1252;
        }

        // Built-in English text, used when a language file is
        // missing a key (mirrors lang/English.ini).
        private static readonly Dictionary<string, string> English =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "general", "General" },
            { "settings", "Settings" },
            { "about", "About" },
            { "starting", "Starting..." },
            { "logfiles", "Log files" },
            { "language", "Language" },
            { "browser_at_startup", "Open browser at startup" },
            { "hide_at_startup", "Hide USBWebserver at startup" },
            { "root_dir", "Root dir" },
            { "port_apache", "Port apache" },
            { "port_mysql", "Port MySQL" },
            { "save", "Save" },
            { "exit", "Close" },
            { "about_text", "" },
            { "start_all", "Start all" },
            { "stop_all", "Stop all" },
            { "restart_all", "Restart all" },
            { "start", "Start" },
            { "stop", "Stop" },
            { "restart", "Restart" },
            { "open", "Open" },
            { "status_running", "Running" },
            { "status_stopped", "Stopped" },
            { "port_label", "Port" },
            { "browse", "Browse..." },
            { "login_info", "MySQL / phpMyAdmin login:  user root  •  password usbw" },
            { "apache_note", "Apache errors are in apache2\\logs\\error.log." },
            { "mysql_note", "Login: user root  •  password usbw\nMySQL errors are in the .err files in mysql\\data." },
            { "config_note", "Changes are saved to settings\\usbwebserver.ini and\napply the next time the servers start." },
            { "slogan", "Your portable web server, ready in seconds" },
            { "about_info",
                "Portable web server for Windows, with Apache, PHP, " +
                "MySQL and phpMyAdmin. Just unzip it anywhere " +
                "(or on a USB drive), open it and use it.\n\n" +
                "Components: Apache 2.4.65  •  PHP 8.4.12  •  " +
                "MySQL 8.0.41  •  phpMyAdmin 5.2.3\n" +
                "MySQL / phpMyAdmin login: user root, password usbw.\n\n" +
                "Based on the original USBWebserver project " +
                "(www.UsbWebserver.net), with updated components " +
                "and this new, open-source launcher." },
            { "choose_root", "Choose the website root folder" },
            { "msg_apache_not_running", "Apache is not running yet. Click Start first." },
            { "msg_browser_failed", "Could not open the browser.\n" },
            { "msg_root_failed", "Could not open the root folder.\n" },
            { "msg_port_in_use",
                "Port {0} is already in use by another program.\n\n" +
                "Close the program using that port, or change the port " +
                "in settings\\usbwebserver.ini and open the launcher again." },
            { "msg_server_stopped",
                "The server stopped right after starting.\n\n" +
                "See the messages in the log. " +
                "Apache errors are also in apache2\\logs\\error.log " +
                "and MySQL errors in the .err files inside mysql\\data." },
            { "msg_tray_balloon",
                "USBWebServer keeps running in the background, " +
                "in the system tray. Double-click the icon " +
                "to reopen the window." },
            { "msg_root_empty", "Enter the root folder." },
            { "msg_root_missing", "The root folder does not exist:\n{0}\n\nSave anyway?" },
            { "msg_ports_equal", "The Apache and MySQL ports cannot be the same." },
            { "msg_save_failed", "Could not save the settings.\n" },
            { "msg_saved_running",
                "Settings saved to the ini. Since a server is running, " +
                "close and reopen the launcher for the new values to apply." },
            { "msg_saved",
                "Settings saved. They apply the next time " +
                "the servers start." },
            { "check_updates", "Check for updates" },
            { "checking_updates", "Checking..." },
            { "msg_update_available",
                "A new version of USBWebServer is available: v{0}\n" +
                "You are running v{1}.\n\n" +
                "Open the download page now?" },
            { "msg_update_none",
                "USBWebServer is up to date (v{0})." },
            { "msg_update_failed",
                "Could not check for updates.\n" +
                "Check your internet connection and try again." },
            { "msg_update_balloon",
                "A new version of USBWebServer is available: v{0}. " +
                "Click here to open the download page." }
        };

        private static readonly Dictionary<string, string> Portuguese =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "general", "Geral" },
            { "settings", "Configurações" },
            { "about", "Sobre" },
            { "starting", "Iniciando..." },
            { "logfiles", "Registro de mensagens" },
            { "language", "Idioma" },
            { "browser_at_startup", "Abrir navegador ao iniciar" },
            { "hide_at_startup", "Ocultar USBWebserver ao iniciar" },
            { "root_dir", "Pasta raiz" },
            { "port_apache", "Porta do Apache" },
            { "port_mysql", "Porta do MySQL" },
            { "save", "Salvar" },
            { "exit", "Sair" },
            { "about_text", "" },
            { "start_all", "Iniciar tudo" },
            { "stop_all", "Parar tudo" },
            { "restart_all", "Reiniciar tudo" },
            { "start", "Iniciar" },
            { "stop", "Parar" },
            { "restart", "Reiniciar" },
            { "open", "Abrir" },
            { "status_running", "Rodando" },
            { "status_stopped", "Parado" },
            { "port_label", "Porta" },
            { "browse", "Procurar..." },
            { "login_info", "Login do MySQL / phpMyAdmin:  usuário root  •  senha usbw" },
            { "apache_note", "Erros do Apache ficam em apache2\\logs\\error.log." },
            { "mysql_note", "Login: usuário root  •  senha usbw\nErros do MySQL ficam nos arquivos .err em mysql\\data." },
            { "config_note", "As mudanças são gravadas em settings\\usbwebserver.ini e\nvalem na próxima inicialização dos servidores." },
            { "slogan", "Seu servidor web portátil, pronto em segundos" },
            { "about_info",
                "Portable web server for Windows, with Apache, PHP, " +
                "MySQL and phpMyAdmin. Just unzip it anywhere " +
                "(or on a USB drive), open it and use it.\n\n" +
                "Components: Apache 2.4.65  •  PHP 8.4.12  •  " +
                "MySQL 8.0.41  •  phpMyAdmin 5.2.3\n" +
                "MySQL / phpMyAdmin login: user root, password usbw.\n\n" +
                "Based on the original USBWebserver project " +
                "(www.UsbWebserver.net), with updated components " +
                "and this new, open-source launcher." },
            { "choose_root", "Choose the website root folder" },
            { "msg_apache_not_running", "Apache is not running yet. Click Start first." },
            { "msg_browser_failed", "Could not open the browser.\n" },
            { "msg_root_failed", "Could not open the root folder.\n" },
            { "msg_port_in_use",
                "Port {0} is already in use by another program.\n\n" +
                "Close the program using that port, or change the port " +
                "in settings\\usbwebserver.ini and open the launcher again." },
            { "msg_server_stopped",
                "The server stopped right after starting.\n\n" +
                "See the messages in the log. " +
                "Apache errors are also in apache2\\logs\\error.log " +
                "and MySQL errors in the .err files inside mysql\\data." },
            { "msg_tray_balloon",
                "USBWebServer keeps running in the background, " +
                "in the system tray. Double-click the icon " +
                "to reopen the window." },
            { "msg_root_empty", "Enter the root folder." },
            { "msg_root_missing", "The root folder does not exist:\n{0}\n\nSave anyway?" },
            { "msg_ports_equal", "The Apache and MySQL ports cannot be the same." },
            { "msg_save_failed", "Could not save the settings.\n" },
            { "msg_saved_running",
                "Settings saved to the ini. Since a server is running, " +
                "close and reopen the launcher for the new values to apply." },
            { "msg_saved",
                "Settings saved. They apply the next time " +
                "the servers start." },
            { "check_updates", "Verificar atualizações" },
            { "checking_updates", "Verificando..." },
            { "msg_update_available",
                "Uma versão nova do USBWebServer está disponível: v{0}\n" +
                "Você está usando a v{1}.\n\n" +
                "Abrir a página de download agora?" },
            { "msg_update_none",
                "O USBWebServer está atualizado (v{0})." },
            { "msg_update_failed",
                "Não consegui verificar atualizações.\n" +
                "Confira sua internet e tente de novo." },
            { "msg_update_balloon",
                "Uma versão nova do USBWebServer está disponível: v{0}. " +
                "Clique aqui para abrir a página de download." }
        };
    }
}
