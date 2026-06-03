using System.Reflection;

namespace JUMP_and_RUN
{
    internal static class AppBuildInfo
    {
        public const string ReleaseLabel = "V5.6.9";

        public static string AssemblyVersionString
        {
            get
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version ?? new System.Version(0, 0, 0, 0);

                if (version.Revision > 0)
                    return version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;

                return version.Major + "." + version.Minor + "." + version.Build;
            }
        }

        public static string DisplayVersion => ReleaseLabel + "   |   Build " + AssemblyVersionString;

        public static string WindowTitleSuffix => " (" + ReleaseLabel + ")";
    }
}
