using System;
using System.IO;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal static class GameStorage
    {
        // Tests setzen dies vor dem Laden der Stores auf ein eigenes Verzeichnis.
        internal static string RootOverride { get; set; }
        internal static string LocalAppData => RootOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static string SettingsDirectory => RootOverride == null ? Application.UserAppDataPath : Path.Combine(RootOverride, "Settings");
    }
}
