using System;
using System.IO;
#if !MOBILE
using System.Windows.Forms;
#endif

namespace JUMP_and_RUN
{
    internal static class GameStorage
    {
        // Tests setzen dies vor dem Laden der Stores auf ein eigenes Verzeichnis.
        internal static string RootOverride { get; set; }
        internal static string LocalAppData => RootOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#if MOBILE
        internal static string SettingsDirectory => Path.Combine(LocalAppData,"Settings");
#else
        internal static string SettingsDirectory => RootOverride == null ? Application.UserAppDataPath : Path.Combine(RootOverride, "Settings");
#endif
    }
}
