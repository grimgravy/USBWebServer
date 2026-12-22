using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace USBWebServer
{
    /// <summary>
    /// Lê settings/usbwebserver.ini e gera os arquivos de configuração
    /// do Apache, do PHP e do MySQL a partir dos modelos em settings/,
    /// substituindo os placeholders pelo caminho atual da pasta.
    /// Assim o pacote continua portátil (funciona de pendrive).
    /// </summary>
    internal sealed class LauncherConfig
    {
        public string BaseDir { get; private set; }
        public int ApachePort { get; private set; }
        public int MysqlPort { get; private set; }
        public string RootDir { get; private set; }

        // Opções da seção [algemeen], com as mesmas chaves do
        // USBWebserver original: "local" abre o navegador quando o
        // Apache sobe; "hide" abre o programa oculto na bandeja.
        public bool OpenBrowserOnStart { get; private set; }
        public bool HideOnStart { get; private set; }

        // Interface language: name of a file in the lang folder
        // (without .ini), stored in the original "lang" key.
        // Empty means Portuguese, the launcher default.
        public string LanguageName { get; private set; }
        public string ApacheExe
        {
            get { return Path.Combine(BaseDir, "apache2", "bin", "httpd_usbwv8.exe"); }
        }

        public string MysqlExe
        {
            get { return Path.Combine(BaseDir, "mysql", "bin", "mysqld_usbwv8.exe"); }
        }

        public string HttpdConf
        {
            get { return Path.Combine(BaseDir, "apache2", "conf", "httpd.conf"); }
        }

        public string MysqlIni
        {
            get { return Path.Combine(BaseDir, "mysql", "my.ini"); }
        }

        private LauncherConfig()
        {
        }

        public static LauncherConfig Load()
        {
            LauncherConfig config = new LauncherConfig();
            config.BaseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            config.ApachePort = 8080;
            config.MysqlPort = 3307;
            config.RootDir = Path.Combine(config.BaseDir, "root");
            config.LanguageName = "";

            string iniPath = Path.Combine(config.BaseDir, "settings", "usbwebserver.ini");
            if (!File.Exists(iniPath))
                return config;

            Dictionary<string, Dictionary<string, string>> ini = ParseIni(iniPath);

            int port;
            string value;
            if (TryGet(ini, "apache", "port", out value) &&
                int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) &&
                port > 0 && port <= 65535)
            {
                config.ApachePort = port;
            }

            if (TryGet(ini, "mysql", "port", out value) &&
                int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) &&
                port > 0 && port <= 65535)
            {
                config.MysqlPort = port;
            }

            if (TryGet(ini, "algemeen", "root", out value) && !string.IsNullOrWhiteSpace(value))
            {
                string root = value.Trim().Replace("{path}", config.BaseDir);
                if (!Path.IsPathRooted(root))
                    root = Path.Combine(config.BaseDir, root);
                config.RootDir = Path.GetFullPath(root);
            }

            if (TryGet(ini, "algemeen", "local", out value))
                config.OpenBrowserOnStart = IsIniTrue(value);

            if (TryGet(ini, "algemeen", "hide", out value))
                config.HideOnStart = IsIniTrue(value);

            if (TryGet(ini, "algemeen", "lang", out value) &&
                !string.IsNullOrWhiteSpace(value))
            {
                config.LanguageName = value.Trim();
            }

            return config;
        }

        // No ini do original as opções são 1 (ligado) e 0 (desligado);
        // aceitamos também "true" por tolerância.
        private static bool IsIniTrue(string value)
        {
            string text = (value ?? "").Trim();
            return text == "1" ||
                string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Grava porta do Apache, porta do MySQL, pasta raiz e as
        /// opções de abrir o navegador / ocultar ao iniciar em
        /// settings/usbwebserver.ini, preservando as demais linhas e
        /// seções do arquivo. Se applyToMemory for true, portas e raiz
        /// novas também passam a valer neste lançador já aberto; as
        /// duas opções valem de imediato em qualquer caso (a de
        /// ocultar, naturalmente, só na próxima abertura do programa).
        /// </summary>
        public void SaveSettings(int apachePort, int mysqlPort, string rootDir,
            bool openBrowserOnStart, bool hideOnStart, bool applyToMemory)
        {
            string settingsDir = Path.Combine(BaseDir, "settings");
            Directory.CreateDirectory(settingsDir);
            string iniPath = Path.Combine(settingsDir, "usbwebserver.ini");

            string rootValue = ToIniRootValue(rootDir);

            List<string> lines = new List<string>();
            if (File.Exists(iniPath))
                lines.AddRange(File.ReadAllLines(iniPath));

            SetIniValue(lines, "apache", "port",
                apachePort.ToString(CultureInfo.InvariantCulture));
            SetIniValue(lines, "mysql", "port",
                mysqlPort.ToString(CultureInfo.InvariantCulture));
            SetIniValue(lines, "algemeen", "root", rootValue);
            SetIniValue(lines, "algemeen", "local",
                openBrowserOnStart ? "1" : "0");
            SetIniValue(lines, "algemeen", "hide",
                hideOnStart ? "1" : "0");

            File.WriteAllLines(iniPath, lines.ToArray(), new UTF8Encoding(false));

            OpenBrowserOnStart = openBrowserOnStart;
            HideOnStart = hideOnStart;

            if (applyToMemory)
            {
                ApachePort = apachePort;
                MysqlPort = mysqlPort;
                string root = rootDir.Trim().Replace("{path}", BaseDir);
                if (!Path.IsPathRooted(root))
                    root = Path.Combine(BaseDir, root);
                RootDir = Path.GetFullPath(root);
            }
        }

        /// <summary>
        /// Grava só o idioma da interface em settings/usbwebserver.ini
        /// (chave "lang" da seção [algemeen], a mesma do original),
        /// preservando as demais linhas. Vale de imediato.
        /// </summary>
        public void SaveLanguage(string languageName)
        {
            string settingsDir = Path.Combine(BaseDir, "settings");
            Directory.CreateDirectory(settingsDir);
            string iniPath = Path.Combine(settingsDir, "usbwebserver.ini");

            List<string> lines = new List<string>();
            if (File.Exists(iniPath))
                lines.AddRange(File.ReadAllLines(iniPath));

            SetIniValue(lines, "algemeen", "lang", languageName ?? "");
            File.WriteAllLines(iniPath, lines.ToArray(), new UTF8Encoding(false));
            LanguageName = languageName ?? "";
        }

        // Pasta raiz dentro da pasta do USBWebServer é gravada com
        // {path}, para o pacote continuar portátil.
        private string ToIniRootValue(string rootDir)
        {
            string root = rootDir.Trim().Replace("{path}", BaseDir);
            if (!Path.IsPathRooted(root))
                root = Path.Combine(BaseDir, root);
            root = Path.GetFullPath(root);

            string baseWithSeparator = BaseDir.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (root.StartsWith(baseWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                string relative = root.Substring(baseWithSeparator.Length);
                return "{path}/" + ToForwardSlashes(relative);
            }
            return ToForwardSlashes(root);
        }

        // Troca o valor de uma chave na seção indicada, mantendo o
        // resto do arquivo. Cria a seção/chave se ainda não existir.
        private static void SetIniValue(List<string> lines, string section,
            string key, string value)
        {
            string currentSection = null;
            int sectionLine = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    currentSection = line.Substring(1, line.Length - 2).Trim();
                    if (string.Equals(currentSection, section,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        sectionLine = i;
                    }
                    continue;
                }

                if (!string.Equals(currentSection, section,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int equals = line.IndexOf('=');
                if (equals <= 0)
                    continue;
                string existingKey = line.Substring(0, equals).Trim();
                if (string.Equals(existingKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = key + "=" + value;
                    return;
                }
            }

            if (sectionLine >= 0)
            {
                // Seção existe, mas a chave não: insere logo depois dela.
                lines.Insert(sectionLine + 1, key + "=" + value);
            }
            else
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0)
                    lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(key + "=" + value);
            }
        }

        /// <summary>
        /// Gera apache2/conf/httpd.conf, php/php.ini e mysql/my.ini
        /// a partir dos modelos em settings/.
        /// </summary>
        public void GenerateConfigFiles()
        {
            string forwardBase = ToForwardSlashes(BaseDir);
            string forwardRoot = ToForwardSlashes(RootDir);

            GenerateFromTemplate(
                Path.Combine(BaseDir, "settings", "httpd.conf"),
                HttpdConf,
                forwardBase, forwardRoot);

            GenerateFromTemplate(
                Path.Combine(BaseDir, "settings", "php.ini"),
                Path.Combine(BaseDir, "php", "php.ini"),
                forwardBase, forwardRoot);

            // O modelo settings/my.ini hoje não tem placeholders, mas
            // substituímos mesmo assim, caso um dia passe a ter.
            GenerateFromTemplate(
                Path.Combine(BaseDir, "settings", "my.ini"),
                MysqlIni,
                forwardBase, forwardRoot);

            Directory.CreateDirectory(Path.Combine(BaseDir, "apache2", "logs"));
        }

        private void GenerateFromTemplate(string templatePath, string destinationPath,
            string forwardBase, string forwardRoot)
        {
            if (!File.Exists(templatePath))
            {
                throw new FileNotFoundException(
                    "Modelo de configuração não encontrado: " + templatePath +
                    "\nConfira se a pasta settings está ao lado do executável.",
                    templatePath);
            }

            string text = File.ReadAllText(templatePath);
            text = text.Replace("{path}", forwardBase);
            text = text.Replace("{rootdir}", forwardRoot);
            text = text.Replace("{port}", ApachePort.ToString(CultureInfo.InvariantCulture));

            string destinationDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(destinationDir))
                Directory.CreateDirectory(destinationDir);

            // Guarda uma cópia do arquivo antigo na primeira vez, para
            // o caso de alguém ter editado a configuração na mão.
            string backupPath = destinationPath + ".bak";
            if (File.Exists(destinationPath) && !File.Exists(backupPath))
            {
                try { File.Copy(destinationPath, backupPath); }
                catch { /* backup é só uma cortesia; não trava a inicialização */ }
            }

            File.WriteAllText(destinationPath, text, new UTF8Encoding(false));
        }

        private static string ToForwardSlashes(string path)
        {
            return path.Replace('\\', '/');
        }

        private static bool TryGet(Dictionary<string, Dictionary<string, string>> ini,
            string section, string key, out string value)
        {
            value = null;
            Dictionary<string, string> values;
            if (!ini.TryGetValue(section, out values))
                return false;
            return values.TryGetValue(key, out value);
        }

        private static Dictionary<string, Dictionary<string, string>> ParseIni(string path)
        {
            Dictionary<string, Dictionary<string, string>> result =
                new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> current = null;

            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                    continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    string section = line.Substring(1, line.Length - 2).Trim();
                    if (!result.TryGetValue(section, out current))
                    {
                        current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        result[section] = current;
                    }
                    continue;
                }

                int equals = line.IndexOf('=');
                if (equals <= 0 || current == null)
                    continue;

                string key = line.Substring(0, equals).Trim();
                string value = line.Substring(equals + 1).Trim();
                current[key] = value;
            }

            return result;
        }
    }
}
