#if DEBUGSHOTS
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Astroport.Scene;

namespace Astroport.Ui;

/// <summary>
/// Development only: runs a script of steps against the real window, saves pictures of it and measures its frames.
/// ASTROPORT_SCRIPT="wait 1500; shot home; go Graphics; wait 900; shot graphics; key Down; frames; quit"
/// </summary>
internal static class Probe
{
    /// <summary>ASTROPORT_FEED: a server of this PC that answers in the place of GitHub.</summary>
    internal static HttpClient? Feed() => Environment.GetEnvironmentVariable("ASTROPORT_FEED") is { Length: > 0 } local ? new HttpClient(new Elsewhere(new Uri(local)) { InnerHandler = new HttpClientHandler() }) : null;

    private sealed class Elsewhere(Uri local) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            request.RequestUri = new Uri(local, "/" + request.RequestUri!.Host + request.RequestUri.PathAndQuery);
            return base.SendAsync(request, token);
        }
    }

    public static void Attach(Window window)
    {
        if (Environment.GetEnvironmentVariable("ASTROPORT_SCRIPT") is not { Length: > 0 } script) return;
        var folder = Environment.GetEnvironmentVariable("ASTROPORT_SHOTS") ?? ".";
        if (Environment.GetEnvironmentVariable("ASTROPORT_SIZE") is { Length: > 0 } size)
        {
            var parts = size.Split('x');
            window.Width = double.Parse(parts[0]); window.Height = double.Parse(parts[1]);
        }
        window.Topmost = true;
        window.ShowActivated = false;
        if (Environment.GetEnvironmentVariable("ASTROPORT_AT") is { Length: > 0 } at)
        {
            var parts = at.Split(',');
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = new PixelPoint(int.Parse(parts[0]), int.Parse(parts[1]));
        }
        SkyView.Frames = new List<double>(100000);
        window.Opened += async (_, _) =>
        {
            var log = new List<string>();
            try
            {
                foreach (var step in script.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var word = step.Split(' ', 2);
                    var rest = word.Length > 1 ? word[1] : "";
                    switch (word[0])
                    {
                        case "wait": await Task.Delay(int.Parse(rest)); break;
                        case "go": ((Shell)window).Go(Enum.Parse<Room>(rest)); break;
                        case "option": var p = rest.Split(' '); ((Shell)window).OpenOption(Enum.Parse<Room>(p[0]), p[1]); break;
                        case "find": ((Shell)window).Search(); await Task.Delay(250); (Glass.Current!.Top as Finder)!.Write(rest); break;
                        case "seek": log.Add(rest + " -> " + string.Join(", ", Finder.Find(rest, Session.Current).Select(o => o.Id)) + $" of {Options.All.Length}; plain {Finder.Plain("Iluminación Ñandú")}"); break;
                        case "lang": Text.Say.Use(Text.Tongue.Find(rest)); break;
                        case "key":
                            var target = window.FocusManager?.GetFocusedElement() as Interactive ?? window;
                            target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Enum.Parse<Key>(rest), Source = target });
                            break;
                        case "shot": log.Add($"{Program.Started} {rest}: {((Shell)window).Where} {DateTime.Now:ss.fff}"); Capture(window, Path.Combine(folder, rest + ".png")); break;
                        case "mark": SkyView.Frames.Clear(); break;
                        case "frames": log.Add(rest + ": " + Pace()); break;
                        case "act": Options.All.First(o => o.Id == rest).Do!(Session.Current); break;
                        case "stage": var q = rest.Split(' '); Session.Current.Journey.Pretend(q[0], q.Length > 1 ? double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) : 0); break;
                        case "pad": ((Shell)window).Press(Enum.Parse<Input.PadKeys>(rest), true); break;
                        case "lists": await Lists((Shell)window, rest, log); break;
                        case "walk": await Walk((Shell)window, log); break;
                        case "missing": log.AddRange(Text.Say.Missing.Select(t => "NO TEXT " + t)); break;
                        case "fit": log.AddRange(Fit.Problems(window, rest)); break;
                        case "tour": await Tour((Shell)window, rest, folder, log); break;
                        case "check": Session.Current.Journey.Check(rest); break;
                        case "prepare": _ = Session.Current.Journey.PrepareAsync(); break;
                        case "repair": _ = Session.Current.Journey.RepairAsync(false); break;
                        case "play": window.Topmost = false; _ = Session.Current.Journey.PlayAsync(); break;
                        case "end": Session.Current.Journey.End(); break;
                        case "until": await Until(rest, log); break; // until Found|Rest 120
                        case "first": log.Add(First()); break;
                        case "options": Reference.Write(rest); break;
                        case "quit": File.WriteAllLines(Path.Combine(folder, "log.txt"), log); window.Close(); break;
                    }
                }
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(folder, "log.txt"), ex.ToString()); window.Close(); }
        };
    }

    /// <summary>Waits for a stage and writes down everything the launcher says meanwhile.</summary>
    private static async Task Until(string rest, List<string> log)
    {
        var parts = rest.Split(' ');
        var wanted = parts[0].Split('|').Select(Enum.Parse<Stage>).ToArray();
        var journey = Session.Current.Journey;
        var clock = Stopwatch.StartNew();
        var said = "";
        while (clock.Elapsed.TotalSeconds < double.Parse(parts[1]))
        {
            var now = $"{journey.Stage}: {journey.Title.English} / {System.Text.RegularExpressions.Regex.Replace(journey.Line.English, "[0-9.,]+", "#")}";
            if (now != said) log.Add(FormattableString.Invariant($"{clock.Elapsed.TotalSeconds,6:0.0} s  {journey.Progress,5:P0}  {said = now}"));
            if (journey.Trouble is { } trouble) { log.Add($"TROUBLE {trouble.What.English} | {trouble.Then.English} | {trouble.Technical}"); if (!wanted.Contains(Stage.Trouble)) return; }
            if (wanted.Contains(journey.Stage)) return;
            await Task.Delay(100);
        }
        log.Add($"TIMEOUT waiting for {parts[0]}, at {journey.Stage}");
    }

    /// <summary>Every page and stage in every language ("tour"), or in some ("tour ja zh"), with a picture of each ("tour ja +").</summary>
    private static async Task Tour(Shell shell, string which, string folder, List<string> log)
    {
        var journey = Session.Current.Journey;
        var pictures = which.Contains('+');
        var codes = which.Replace("+", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var tongue in Text.Tongue.All.Where(t => codes.Length == 0 || codes.Contains(t.Code)))
        {
            Text.Say.Use(tongue);
            async Task Look(string name, int wait)
            {
                await Task.Delay(wait);
                log.AddRange(Fit.Problems(shell, tongue.Code + " " + name));
                if (pictures) Capture(shell, Path.Combine(folder, $"{tongue.Code}-{name}.png"));
            }
            foreach (var room in Enum.GetValues<Room>()) { shell.Go(room); await Look(room.ToString(), 650); }
            log.AddRange(Fit.Lessons(shell.MoonPlace, tongue.Code));
            shell.Go(Room.Home);
            foreach (var stage in new[] { "choose", "found", "found 1", "setup 0.4", "shaders 0.55", "opening", "playing", "trouble 0", "trouble 1", "trouble 2", "trouble 3", "trouble 4", "copy", "rest" })
            {
                var q = stage.Split(' ');
                journey.Pretend(q[0], q.Length > 1 ? double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) : 0);
                await Look(stage.Replace(' ', '_'), 650);
            }
        }
        log.Add("tour done");
    }

    /// <summary>Opens every list of every page, in each language, and looks for texts that do not fit.</summary>
    private static async Task Lists(Shell shell, string codes, List<string> log)
    {
        foreach (var code in codes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            Text.Say.Use(Text.Tongue.Find(code));
            var opened = 0;
            foreach (var room in Enum.GetValues<Room>().Skip(1))
            {
                shell.Go(room);
                await Task.Delay(450);
                foreach (var option in Options.All.Where(o => o.Room == room && o.Kind == Kind.Picker && o.Shown(Session.Current)).ToArray())
                {
                    if (!shell.OpenOption(room, option.Id)) continue;
                    await Task.Delay(120);
                    shell.Press(Input.PadKeys.Accept, false);
                    await Task.Delay(260);
                    if (Glass.Current?.Top is not PopList) { log.Add($"NO LIST {code} {option.Id}"); continue; }
                    opened++;
                    log.AddRange(Fit.Problems(shell, $"{code} list {option.Id}").Where(p => !p.StartsWith("OVER")));
                    shell.Press(Input.PadKeys.Back, false);
                    await Task.Delay(230);
                }
            }
            log.Add($"{code}: {opened} lists");
        }
    }

    /// <summary>Goes through every page only with the buttons of a controller and says which options it never reached.</summary>
    private static async Task Walk(Shell shell, List<string> log)
    {
        string Here() => shell.FocusManager?.GetFocusedElement() switch { Row row => row.Id, Control { } other => other.GetType().Name + "@" + (int)(other.TranslatePoint(default, shell)?.Y ?? 0), _ => "nothing" };
        async Task Press(Input.PadKeys key) { shell.Press(key, true); await Task.Delay(45); }
        foreach (var room in Enum.GetValues<Room>())
        {
            if (room > 0) await Press(Input.PadKeys.Next);
            await Task.Delay(700);
            var seen = new List<string> { Here() };
            for (int i = 0, still = 0; i < 160 && still < 3; i++)
            {
                var before = Here();
                await Press(Input.PadKeys.Down);
                still = Here() == before ? still + 1 : 0;
                if (still == 0) seen.Add(Here());
            }
            var rows = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell).OfType<Row>().Where(r => r.IsEffectivelyVisible && r.Focusable).Select(r => r.Id).Distinct().ToArray();
            var lost = rows.Except(seen).ToArray();
            log.Add($"walk {room}: {seen.Count} stops, {rows.Length} rows, not reached: {(lost.Length == 0 ? "none" : string.Join(", ", lost))}; ends on {seen[^1]}");
            // And back up to the menu.
            for (int i = 0, still = 0; i < 160 && still < 3; i++) { var before = Here(); await Press(Input.PadKeys.Up); still = Here() == before ? still + 1 : 0; }
            log.Add($"walk {room}: up again ends on {Here()}");
        }
    }

    private static string First()
    {
        var start = Process.GetCurrentProcess().StartTime.ToUniversalTime();
        var now = DateTime.UtcNow;
        var ago = Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency - (_first ??= SkyView.Frames![0]);
        return FormattableString.Invariant($"first frame {(now - start).TotalMilliseconds - ago:0} ms");
    }

    private static double? _first;

    private static string Pace()
    {
        var frames = SkyView.Frames!.ToArray();
        var gaps = frames.Zip(frames.Skip(1), (a, b) => b - a).OrderBy(v => v).ToArray();
        if (gaps.Length < 10) return "no frames";
        return FormattableString.Invariant($"{gaps.Length} frames; average {1000 / gaps.Average():0.0} fps; median {gaps[gaps.Length / 2]:0.00} ms; p99 {gaps[(int)(gaps.Length * 0.99)]:0.00} ms; worst {gaps[^1]:0.00} ms");
    }

    /// <summary>What the screen really shows: the shader only exists on the graphics card.</summary>
    private static void Capture(Window window, string file)
    {
        var at = window.PointToScreen(default);
        var scale = window.RenderScaling;
        if (!OperatingSystem.IsWindows())
        {
            var area = $"{(int)(window.Bounds.Width * scale)}x{(int)(window.Bounds.Height * scale)}+{at.X}+{at.Y}";
            using var import = System.Diagnostics.Process.Start("import", ["-window", "root", "-crop", area, "+repage", file]);   // ImageMagick
            import.WaitForExit();
            return;
        }
        Screen.Save(file, at.X, at.Y, (int)(window.Bounds.Width * scale), (int)(window.Bounds.Height * scale));
    }

    private static class Screen
    {
        public static unsafe void Save(string file, int x, int y, int w, int h)
        {
            var screen = GetDC(0);
            var memory = CreateCompatibleDC(screen);
            var header = new Header { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            var bitmap = CreateDIBSection(memory, ref header, 0, out var bits, 0, 0);
            var old = SelectObject(memory, bitmap);
            BitBlt(memory, 0, 0, w, h, screen, x, y, 0x00CC0020);
            using (var pixels = new SkiaSharp.SKPixmap(new SkiaSharp.SKImageInfo(w, h, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Opaque), bits))
            using (var data = pixels.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
            using (var output = File.Create(file)) data.SaveTo(output);
            SelectObject(memory, old); DeleteObject(bitmap); DeleteDC(memory); ReleaseDC(0, screen);
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, SizeImage, X, Y, Used, Important; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetDC(nint w);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int ReleaseDC(nint w, nint dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, ref Header info, uint usage, out nint bits, nint section, uint offset);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint item);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool BitBlt(nint to, int x, int y, int w, int h, nint from, int sx, int sy, uint rop);
    }
}
#endif
