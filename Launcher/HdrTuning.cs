using System.Diagnostics;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

/// <summary>Opens the calibration on the game's display, in its own process, and keeps the three values it returns.</summary>
internal static class HdrTuning
{
    private static bool _open;

    /// <summary>The game makes its own HDR and Windows would convert it once more.</summary>
    public static bool Doubled(Session session)
    {
        if (!HdrOptions.Requested(session.Settings.HdrMode, session.Hdr)) return false;
        var folder = Path.Combine(session.Root, "Build", "RunHybrid");
        try { return HdrDisplay.AutoHdrForGame(Directory.Exists(folder) ? Directory.GetFiles(folder, "AstroBot*.exe") : []); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public static async void Start(Session session)
    {
        if (_open) return;
        _open = true;
        var file = Path.Combine(Path.GetTempPath(), $"astroport-hdr-{Guid.NewGuid():N}.txt");
        try
        {
            var s = session.Settings;
            var start = new ProcessStartInfo(AppPath.Executable) { UseShellExecute = false };
            foreach (var arg in new[] { HdrCalibration.Argument, file, $"{s.HdrPeak}", $"{s.HdrFullFrame}", $"{s.HdrPaperWhite}", Say.Tongue.Code }) start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("The calibration did not start.");
            await process.WaitForExitAsync();
            switch (process.ExitCode)
            {
                case 0:
                    var values = HdrCalibrationResult.Parse(await File.ReadAllTextAsync(file)) ?? throw new InvalidDataException("The calibration returned nothing.");
                    session.Change(x => (x.HdrPeak, x.HdrFullFrame, x.HdrPaperWhite) = (values.Peak, values.FullFrame, values.PaperWhite));
                    break;
                case 1: break; // left with Esc
                case 2: Ask.Tell(new("HDR is off in Windows"), new("Turn it on in Settings, System, Display, for the screen the game uses. Then calibrate again.")); break;
                default: throw new InvalidOperationException(File.Exists(file + ".error") ? await File.ReadAllTextAsync(file + ".error") : $"exit code {process.ExitCode}");
            }
        }
        catch (Exception ex)
        {
            Log.Write("HDR calibration: " + ex);
            Ask.Tell(new("The calibration could not be opened"), new("The brightness can still be set by hand in Advanced."));
        }
        finally
        {
            _open = false;
            foreach (var left in new[] { file, file + ".error" }) try { File.Delete(left); } catch (IOException) { }
        }
    }
}
