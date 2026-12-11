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
            GamepadDevice.Prepare();
            Application.ApplicationExit += (_, __) =>
            {
                AchievementStore.Flush();
                PlayerStatsStore.Flush();
                AppSettings.Save();
                GameAudio.Dispose();
                GamepadDevice.Dispose();
                GameArt.Dispose();
            };

            Application.Run(new LauncherForm());
        }
    }
}
