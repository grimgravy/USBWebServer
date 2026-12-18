using System;
using System.Threading;
using System.Windows.Forms;

namespace USBWebServer
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "USBWebServerLauncher", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "O USBWebServer já está aberto.",
                        "USBWebServer",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }
}
