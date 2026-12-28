using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using AstroHybrid.App.Services;

namespace Astroport;

/// <summary>One window for each installation: two of them would write over each other's settings.</summary>
internal static class Alone
{
    private static Mutex? _held;

    /// <summary>False when this installation is already open: its window comes to the front instead of another one.</summary>
    public static bool Take(string root)
    {
        // Elsewhere a program cannot bring the window of another one forward: opening nothing would look like a failure.
        if (!OperatingSystem.IsWindows()) return true;
        try
        {
            _held = new Mutex(false, Name(root));
            if (Enter(TimeSpan.Zero)) return true;
            if (Show()) return false;
            // The one before is still closing.
            Enter(TimeSpan.FromSeconds(15));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException) { Log.Write("one window: " + ex.Message); }
        return true;
    }

    public static void Leave() { _held?.Dispose(); _held = null; }

    internal static string Name(string root) =>
        @"Local\Astroport-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\', '/').ToUpperInvariant())), 0, 12);

    private static bool Enter(TimeSpan wait)
    {
        try { return _held!.WaitOne(wait); }
        catch (AbandonedMutexException) { return true; } // it was closed by force
    }

    private static bool Show()
    {
        foreach (var other in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(AppPath.Executable)))
            using (other)
            {
                try
                {
                    if (other.Id == Environment.ProcessId || other.MainWindowHandle == 0 || !string.Equals(other.MainModule?.FileName, AppPath.Executable, StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsIconic(other.MainWindowHandle)) ShowWindow(other.MainWindowHandle, 9);
                    return SetForegroundWindow(other.MainWindowHandle);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        return false;
    }

    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int how);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
}
