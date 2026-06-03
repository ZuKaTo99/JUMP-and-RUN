using System;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            AppSettings.Load();
            Application.ApplicationExit += (_, __) => AppSettings.Save();

            Application.Run(new LauncherForm());
        }
    }
}
