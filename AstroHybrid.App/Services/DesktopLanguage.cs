using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AstroHybrid.App.Services
{
    /// <summary>
    /// The language of the desktop, such as "es-AR". The launcher runs without .NET's culture data, where CurrentUICulture
    /// is always the invariant one, so it asks the system.
    /// </summary>
    internal static class DesktopLanguage
    {
        public static string Name { get; } = Read();
        public static string TwoLetters => Name.Split('-')[0].ToLowerInvariant();

        private static string Read()
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    var name = new StringBuilder(85);
                    return LCIDToLocaleName(GetUserDefaultUILanguage(), name, name.Capacity, 0) > 0 ? name.ToString() : "en-US";
                }
                var set = new[] { "LC_ALL", "LC_MESSAGES", "LANG" }.Select(Environment.GetEnvironmentVariable).FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? "";
                set = set.Split('.', '@')[0].Replace('_', '-');
                return set is "" or "C" or "POSIX" ? "en-US" : set;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return "en-US"; }
        }

        [DllImport("kernel32.dll")] private static extern ushort GetUserDefaultUILanguage();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int LCIDToLocaleName(uint locale, StringBuilder name, int size, uint flags);
    }
}
