using System;
using System.Threading;
using System.Windows.Forms;

namespace Ultron
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\Ultron.DesktopCompanion", out firstInstance))
            {
                if (!firstInstance)
                    return;

                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var companion = new CompanionForm())
                    Application.Run(companion);
            }
        }
    }
}
