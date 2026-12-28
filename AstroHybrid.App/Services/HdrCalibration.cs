using System;
using Astroport.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace AstroHybrid.App.Services
{
    // PlayStation-style HDR calibration on the game's display: three screens in HDR10, the symbol at 10,000 nits
    // inside a field at the value being chosen. Raising the field until the symbol disappears finds where the
    // display stops getting brighter: first a small area (peak), then the whole screen (full frame); the third
    // screen picks the brightness of menus and HUD (paper white). It runs as its own process
    // (AstroHybrid.exe --hdr-calibrate <result file> <peak> <full frame> <paper white> [es]) so a graphics driver
    // problem cannot take the launcher down.
    public sealed class HdrCalibrationResult
    {
        public int Peak { get; set; }
        public int FullFrame { get; set; }
        public int PaperWhite { get; set; }

        public string Serialize() => string.Format(CultureInfo.InvariantCulture,
            "peak={0}\nfullframe={1}\npaperwhite={2}\n", Peak, FullFrame, PaperWhite);

        public static HdrCalibrationResult? Parse(string text)
        {
            var result = new HdrCalibrationResult();
            var found = 0;
            foreach (var line in text.Split('\n'))
            {
                var pair = line.Trim().Split('=');
                if (pair.Length != 2 || !int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) continue;
                switch (pair[0])
                {
                    case "peak": result.Peak = value; found |= 1; break;
                    case "fullframe": result.FullFrame = value; found |= 2; break;
                    case "paperwhite": result.PaperWhite = value; found |= 4; break;
                }
            }
            if (found != 7) return null;
            result.Peak = Math.Max(HdrOptions.MinPeak, Math.Min(HdrOptions.MaxPeak, result.Peak));
            result.FullFrame = Math.Max(HdrOptions.MinFullFrame, Math.Min(result.Peak, result.FullFrame));
            result.PaperWhite = HdrOptions.EffectivePaperWhite(result.PaperWhite);
            return result;
        }
    }

    public static class HdrCalibration
    {
        public const string Argument = "--hdr-calibrate";

        // Exit codes: 0 saved, 1 cancelled, 2 no HDR display, 3 graphics error.
        public static int Run(string[] args)
        {
            if (args.Length < 2) return 3;
            var resultPath = args[1];
            int Arg(int index, int fallback) =>
                args.Length > index && int.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : fallback;

            var display = HdrDisplay.Primary();
            if (display == null || !display.HdrOn) return 2;
            var start = new HdrCalibrationResult
            {
                Peak = (int)Math.Round(HdrOptions.EffectivePeak(Arg(2, 0), display)),
                FullFrame = (int)Math.Round(HdrOptions.EffectiveFullFrame(Arg(3, 0), Arg(2, 0), display)),
                PaperWhite = HdrOptions.EffectivePaperWhite(Arg(4, HdrOptions.DefaultPaperWhite)),
            };
            start.Peak = Math.Max(HdrOptions.MinPeak, Math.Min(HdrOptions.MaxPeak, start.Peak));
            start.FullFrame = Math.Max(HdrOptions.MinFullFrame, Math.Min(start.Peak, start.FullFrame));
            try
            {
                using var form = new CalibrationWindow(display, start, args.Length > 5 ? args[5] : null);
                form.Run();
                if (form.Error != null)
                {
                    TryWrite(resultPath + ".error", form.Error);
                    return 3;
                }
                if (!form.Saved) return 1;
                File.WriteAllText(resultPath, form.Values.Serialize());
                return 0;
            }
            catch (Exception ex)
            {
                TryWrite(resultPath + ".error", ex.ToString());
                return 3;
            }
        }

        private static void TryWrite(string path, string text)
        {
            try { File.WriteAllText(path, text); } catch (Exception) { }
        }

        // One screen of the calibration, filled as R10G10B10A2 PQ texels. Pure: tests check the pattern values.
        internal static void FillPattern(uint[] texels, int width, int height, int step, HdrCalibrationResult values)
        {
            var black = HdrOptions.PackPqGrey(0);
            var symbol = HdrOptions.PackPqGrey(10000);
            for (var i = 0; i < texels.Length; i++) texels[i] = black;
            var band = TextBandHeight(height);
            switch (step)
            {
                case 0:
                {
                    // Small area (about 10% of the screen): the display's peak on highlights.
                    var size = (int)(Math.Sqrt(0.10 * width * height));
                    var left = (width - size) / 2;
                    var top = Math.Max(0, (height - band - size) / 2);
                    FillRect(texels, width, left, top, size, size, HdrOptions.PackPqGrey(values.Peak));
                    DrawSymbol(texels, width, left + size / 2, top + size / 2, size / 4, symbol);
                    break;
                }
                case 1:
                {
                    // Everything but the text band: the display's sustained full-screen brightness.
                    FillRect(texels, width, 0, 0, width, height - band, HdrOptions.PackPqGrey(values.FullFrame));
                    var size = Math.Min(width, height) / 4;
                    DrawSymbol(texels, width, width / 2, (height - band) / 2, size / 2, symbol);
                    break;
                }
                default:
                {
                    // Paper white: menu panels and text at the chosen white over a dim scene-like gradient.
                    var top = height / 8;
                    var sceneHeight = height - band - top * 2;
                    for (var y = 0; y < sceneHeight; y++)
                    {
                        var nits = 0.5 + 40.0 * y / Math.Max(1, sceneHeight - 1);
                        FillRect(texels, width, width / 10, top + y, width * 8 / 10, 1, HdrOptions.PackPqGrey(nits));
                    }
                    var white = HdrOptions.PackPqGrey(values.PaperWhite);
                    var panelWidth = width / 4;
                    var panelHeight = sceneHeight / 3;
                    FillRect(texels, width, width / 2 - panelWidth / 2, top + sceneHeight / 2 - panelHeight / 2, panelWidth, panelHeight / 8, white);
                    FillRect(texels, width, width / 2 - panelWidth / 2, top + sceneHeight / 2 + panelHeight / 3, panelWidth, panelHeight / 8, white);
                    DrawSymbol(texels, width, width / 2, top + sceneHeight / 2, panelHeight / 6, white);
                    break;
                }
            }
        }

        /// <summary>For the tests: each line of the three steps, how wide it is drawn and the letters its font lacks.</summary>
        internal static List<(string Text, float Width, string Missing)> Measured(string language, int width, int height)
        {
            var all = new List<(string, float, string)>();
            using var window = new CalibrationWindow(new HdrDisplayInfo { Width = width, Height = height, MaxLuminance = 1013, MaxFullFrameLuminance = 266 }, new HdrCalibrationResult(), language);
            for (var step = 0; step < 3; step++) all.AddRange(window.Measured(step, width, height));
            return all;
        }

        internal static int TextBandHeight(int height) => Math.Max(120, height / 6);

        private static void FillRect(uint[] texels, int width, int left, int top, int w, int h, uint value)
        {
            var height = texels.Length / width;
            for (var y = Math.Max(0, top); y < Math.Min(height, top + h); y++)
            {
                var row = y * width;
                for (var x = Math.Max(0, left); x < Math.Min(width, left + w); x++) texels[row + x] = value;
            }
        }

        // A ring with a cross: thin lines, like the console's symbol, easy to lose once the field clips.
        private static void DrawSymbol(uint[] texels, int width, int cx, int cy, int radius, uint value)
        {
            var height = texels.Length / width;
            var thickness = Math.Max(3, radius / 10);
            for (var y = cy - radius; y <= cy + radius; y++)
            {
                if (y < 0 || y >= height) continue;
                for (var x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 0 || x >= width) continue;
                    var dx = x - cx;
                    var dy = y - cy;
                    var d = Math.Sqrt(dx * dx + dy * dy);
                    var ring = Math.Abs(d - radius * 0.8) <= thickness / 2.0;
                    var cross = d <= radius * 0.55 && (Math.Abs(dx) <= thickness / 2 || Math.Abs(dy) <= thickness / 2);
                    if (ring || cross) texels[y * width + x] = value;
                }
            }
        }

        private sealed class CalibrationWindow : IDisposable
        {
            private readonly HdrDisplayInfo _display;
            private readonly D3DPresenter _presenter = new D3DPresenter();
            private readonly WindowProcedure _procedure;
            private uint[] _texels = Array.Empty<uint>();
            private IntPtr _window;
            private int _step;

            public HdrCalibrationResult Values { get; }
            public bool Saved { get; private set; }
            public string? Error { get; private set; }

            public CalibrationWindow(HdrDisplayInfo display, HdrCalibrationResult start, string? language)
            {
                _display = display;
                Say.Use(Tongue.Find(language));
                Values = start;
                _procedure = OnMessage; // kept alive for as long as Windows can call it
            }

            // A borderless window over the game's display and its message loop, until it closes.
            public void Run()
            {
                const string className = "AstroportHdrCalibration";
                var instance = GetModuleHandleW(null);
                var name = Marshal.StringToHGlobalUni(className);
                var definition = new WindowClass
                {
                    Size = (uint)Marshal.SizeOf<WindowClass>(),
                    Procedure = Marshal.GetFunctionPointerForDelegate(_procedure),
                    Instance = instance,
                    Cursor = IntPtr.Zero,
                    ClassName = name,
                };
                RegisterClassExW(ref definition);
                _window = CreateWindowExW(0x00040000 /* taskbar */, className, "Astroport Deluxe HDR", 0x90000000 /* popup, visible */,
                    _display.Left, _display.Top, _display.Width, _display.Height, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
                Marshal.FreeHGlobal(name);
                if (_window == IntPtr.Zero) throw new InvalidOperationException("Windows did not open the calibration window.");
                SetForegroundWindow(_window);
                try
                {
                    _presenter.Create(_window, _display.Width, _display.Height);
                    Redraw();
                }
                catch (Exception ex)
                {
                    Error = ex.Message;
                    Close();
                }
                while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref message);
            }

            private void Close()
            {
                if (_window == IntPtr.Zero) return;
                var window = _window;
                _window = IntPtr.Zero;
                _presenter.Dispose();
                DestroyWindow(window);
            }

            private IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
            {
                switch (message)
                {
                    case 0x0002: // WM_DESTROY
                        PostQuitMessage(0);
                        return IntPtr.Zero;
                    case 0x0010: // WM_CLOSE
                        Close();
                        return IntPtr.Zero;
                    case 0x0014: // WM_ERASEBKGND
                        return new IntPtr(1);
                    case 0x000F: // WM_PAINT
                        ValidateRect(window, IntPtr.Zero);
                        if (_presenter.Ready) Redraw();
                        return IntPtr.Zero;
                    case 0x0020: // WM_SETCURSOR
                        SetCursor(IntPtr.Zero);
                        return new IntPtr(1);
                    case 0x0100: // WM_KEYDOWN
                        OnKey((int)wParam);
                        return IntPtr.Zero;
                }
                return DefWindowProcW(window, message, wParam, lParam);
            }

            private void OnKey(int key)
            {
                var stepSize = (GetKeyState(0x10) & 0x8000) != 0 ? 100 : 10;
                switch (key)
                {
                    case 0x1B: // Esc
                        Close();
                        return;
                    case 0x27: // Right
                    case 0x26: // Up
                        Change(stepSize);
                        break;
                    case 0x25: // Left
                    case 0x28: // Down
                        Change(-stepSize);
                        break;
                    case 0x0D: // Enter
                    case 0x20: // Space
                        if (_step == 2)
                        {
                            Saved = true;
                            Close();
                            return;
                        }
                        _step++;
                        break;
                    case 0x08: // Backspace
                        if (_step > 0) _step--;
                        break;
                    default:
                        return;
                }
                Redraw();
            }

            private void Change(int delta)
            {
                switch (_step)
                {
                    case 0:
                        Values.Peak = Math.Max(HdrOptions.MinPeak, Math.Min(HdrOptions.MaxPeak, Values.Peak + delta));
                        Values.FullFrame = Math.Min(Values.FullFrame, Values.Peak);
                        break;
                    case 1:
                        Values.FullFrame = Math.Max(HdrOptions.MinFullFrame, Math.Min(Values.Peak, Values.FullFrame + delta));
                        break;
                    default:
                        Values.PaperWhite = Math.Max(HdrOptions.MinPaperWhite, Math.Min(Math.Min(HdrOptions.MaxPaperWhite, Values.Peak), Values.PaperWhite + delta));
                        break;
                }
            }

            private void Redraw()
            {
                try
                {
                    var width = _presenter.Width;
                    var height = _presenter.Height;
                    if (_texels.Length != width * height) _texels = new uint[width * height];
                    FillPattern(_texels, width, height, _step, Values);
                    DrawText(width, height);
                    _presenter.Present(_texels);
                }
                catch (Exception ex)
                {
                    Error = ex.Message;
                    Close();
                }
            }

            // Instructions in the band at the bottom, in greys at paper white (a 256-entry table: no per-pixel PQ).
            private void DrawText(int width, int height)
            {
                var band = TextBandHeight(height);
                var lines = Instructions();
                var lut = new uint[256];
                for (var i = 0; i < 256; i++)
                    lut[i] = i == 0 ? HdrOptions.PackPqGrey(0) : HdrOptions.PackPqGrey(Values.PaperWhite * Math.Pow(i / 255.0, 2.2));
                using var bitmap = new SKBitmap(new SKImageInfo(width, band, SKColorType.Bgra8888, SKAlphaType.Premul));
                using (var canvas = new SKCanvas(bitmap))
                {
                    canvas.Clear(SKColors.Black);
                    var size = Math.Max(14f, band / 9f);
                    using var semibold = SKTypeface.FromFamilyName(Letters, SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
                    using var regular = SKTypeface.FromFamilyName(Letters);
                    using var title = new SKPaint { Typeface = semibold, TextSize = size * 1.25f, IsAntialias = true, Color = SKColors.White };
                    using var body = new SKPaint { Typeface = regular, TextSize = size, IsAntialias = true };
                    var fits = Fitting(lines, title, body, width * 0.9f);
                    if (fits < 1) { size *= fits; title.TextSize *= fits; body.TextSize *= fits; }
                    var x = width / 20f;
                    var y = band / 10f + size * 1.25f;
                    canvas.DrawText(lines[0], x, y, title);
                    y += size * 1.7f;
                    for (var i = 1; i < lines.Length; i++)
                    {
                        body.Color = i == lines.Length - 1 ? SKColors.Gray : SKColors.Gainsboro;
                        canvas.DrawText(lines[i], x, y, body);
                        y += size * 1.5f;
                    }
                }
                var pixels = bitmap.Bytes;
                var top = height - band;
                for (var y = 0; y < band; y++)
                {
                    var offset = (top + y) * width;
                    var row = y * bitmap.RowBytes;
                    for (var x = 0; x < width; x++) _texels[offset + x] = lut[pixels[row + x * 4 + 1]];
                }
            }

            // How much smaller the letters have to be for the longest line to fit.
            private static float Fitting(string[] lines, SKPaint title, SKPaint body, float width) =>
                Math.Min(1, lines.Select((line, i) => width / Math.Max(1, (i == 0 ? title : body).MeasureText(line))).Min());

            public IEnumerable<(string, float, string)> Measured(int step, int width, int height)
            {
                _step = step;
                using var regular = SKTypeface.FromFamilyName(Letters);
                using var title = new SKPaint { Typeface = regular, TextSize = Math.Max(14f, TextBandHeight(height) / 9f) * 1.25f };
                using var body = new SKPaint { Typeface = regular, TextSize = title.TextSize / 1.25f };
                var lines = Instructions();
                var fits = Fitting(lines, title, body, width * 0.9f);
                return lines.Select((line, i) => (line, (i == 0 ? title : body).MeasureText(line) * fits, string.Concat(line.Where(c => !char.IsWhiteSpace(c) && !regular.ContainsGlyph(c))))).ToList();
            }

            private static string Letters => Say.Tongue.Glyphs?.Split(',')[0] ?? "Segoe UI";

            private string[] Instructions()
            {
                string keys = new Say("Left / Right: change (Shift for bigger steps)    Enter: next    Backspace: back    Esc: cancel");
                string Reports(double nits) => new Say($"Windows reports {(int)Math.Round(nits)} nits for this display.") + (Say)keys;
                switch (_step)
                {
                    case 0:
                        return new string[]
                        {
                            new Say($"HDR 1/3 - peak brightness: {Values.Peak} nits"),
                            new Say("Raise the value until the symbol in the square just disappears, then press Enter."),
                            Reports(_display.MaxLuminance),
                        };
                    case 1:
                        return new string[]
                        {
                            new Say($"HDR 2/3 - full-screen brightness: {Values.FullFrame} nits"),
                            new Say("Raise the value until the symbol just disappears, then press Enter."),
                            Reports(_display.MaxFullFrameLuminance),
                        };
                    default:
                        return new string[]
                        {
                            new Say($"HDR 3/3 - menus and HUD: {Values.PaperWhite} nits"),
                            new Say("Choose how bright menus and mid-tones look: 200 suits most rooms, 300 is the game's own. Enter saves."),
                            keys,
                        };
                }
            }

            public void Dispose() => _presenter.Dispose();

            [UnmanagedFunctionPointer(CallingConvention.StdCall)]
            private delegate IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

            [StructLayout(LayoutKind.Sequential)]
            private struct WindowClass
            {
                public uint Size, Style;
                public IntPtr Procedure;
                public int ClassExtra, WindowExtra;
                public IntPtr Instance, Icon, Cursor, Background, MenuName, ClassName, SmallIcon;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Message
            {
                public IntPtr Window;
                public uint Id;
                public IntPtr WParam, LParam;
                public uint Time;
                public int X, Y;
                public uint Private;
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern IntPtr GetModuleHandleW(string? name);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern ushort RegisterClassExW(ref WindowClass definition);
            [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
            private static extern IntPtr CreateWindowExW(uint extended, string className, string title, uint style, int x, int y, int width, int height,
                IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern bool DestroyWindow(IntPtr window);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern bool SetForegroundWindow(IntPtr window);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern int GetMessageW(out Message message, IntPtr window, uint first, uint last);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr DispatchMessageW(ref Message message);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern void PostQuitMessage(int code);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern bool ValidateRect(IntPtr window, IntPtr area);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr SetCursor(IntPtr cursor);
            [DllImport("user32.dll", ExactSpelling = true)] private static extern short GetKeyState(int key);
        }

        // A flip-model DXGI swapchain in R10G10B10A2 with the ST 2084 / BT.2020 colour space (HDR10), filled
        // from the CPU with UpdateSubresource: no shaders. COM calls go through the vtables (d3d11.h/dxgi1_4.h order).
        private sealed unsafe class D3DPresenter : IDisposable
        {
            private IntPtr _device, _context, _swapchain;

            public int Width { get; private set; }
            public int Height { get; private set; }
            public bool Ready => _swapchain != IntPtr.Zero;

            public void Create(IntPtr hwnd, int width, int height)
            {
                Width = Math.Max(1, width);
                Height = Math.Max(1, height);
                Check(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, out _device, out _, out _context), "D3D11CreateDevice");

                var dxgiDevice = Query(_device, new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"));
                IntPtr adapter = IntPtr.Zero, factory = IntPtr.Zero, swapchain1 = IntPtr.Zero;
                try
                {
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)HdrDisplay.Slot(dxgiDevice, 7))(dxgiDevice, &adapter), "IDXGIDevice::GetAdapter");
                    var factoryId = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)HdrDisplay.Slot(adapter, 6))(adapter, &factoryId, &factory), "IDXGIAdapter::GetParent");
                    var desc = new SwapChainDesc1
                    {
                        Width = (uint)Width,
                        Height = (uint)Height,
                        Format = 24, // DXGI_FORMAT_R10G10B10A2_UNORM
                        SampleCount = 1,
                        BufferUsage = 0x20, // DXGI_USAGE_RENDER_TARGET_OUTPUT
                        BufferCount = 2,
                        SwapEffect = 4, // DXGI_SWAP_EFFECT_FLIP_DISCARD
                    };
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, SwapChainDesc1*, IntPtr, IntPtr, IntPtr*, int>)HdrDisplay.Slot(factory, 15))(
                        factory, _device, hwnd, &desc, IntPtr.Zero, IntPtr.Zero, &swapchain1), "IDXGIFactory2::CreateSwapChainForHwnd");
                    _swapchain = Query(swapchain1, new Guid("94d99bdb-f1f8-4ab0-b236-7da0170edab1"));
                    const uint hdr10 = 12; // DXGI_COLOR_SPACE_RGB_FULL_G2084_NONE_P2020
                    uint support;
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint*, int>)HdrDisplay.Slot(_swapchain, 37))(_swapchain, hdr10, &support), "CheckColorSpaceSupport");
                    if ((support & 1) == 0) throw new InvalidOperationException("The display does not accept HDR10 output (is Windows HDR on?).");
                    Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)HdrDisplay.Slot(_swapchain, 38))(_swapchain, hdr10), "SetColorSpace1");
                }
                finally
                {
                    Release(swapchain1);
                    Release(factory);
                    Release(adapter);
                    Release(dxgiDevice);
                }
            }

            public void Present(uint[] texels)
            {
                var textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                IntPtr buffer;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, Guid*, IntPtr*, int>)HdrDisplay.Slot(_swapchain, 9))(_swapchain, 0, &textureId, &buffer), "IDXGISwapChain::GetBuffer");
                try
                {
                    fixed (uint* data = texels)
                        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)HdrDisplay.Slot(_context, 48))(
                            _context, buffer, 0, IntPtr.Zero, data, (uint)(Width * 4), 0);
                }
                finally
                {
                    Release(buffer);
                }
                Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, int>)HdrDisplay.Slot(_swapchain, 8))(_swapchain, 1, 0), "IDXGISwapChain::Present");
            }

            public void Dispose()
            {
                Release(_swapchain);
                Release(_context);
                Release(_device);
                _swapchain = _context = _device = IntPtr.Zero;
            }

            private static void Check(int hr, string what)
            {
                if (hr < 0) throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "{0} failed (0x{1:X8}).", what, hr));
            }

            private static IntPtr Query(IntPtr unknown, Guid iid)
            {
                Check(Marshal.QueryInterface(unknown, ref iid, out var result), "QueryInterface " + iid);
                return result;
            }

            private static void Release(IntPtr unknown)
            {
                if (unknown != IntPtr.Zero) Marshal.Release(unknown);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct SwapChainDesc1
            {
                public uint Width, Height, Format, Stereo, SampleCount, SampleQuality, BufferUsage, BufferCount, Scaling, SwapEffect, AlphaMode, Flags;
            }

            [DllImport("d3d11.dll")]
            private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr featureLevels,
                uint featureLevelCount, uint sdkVersion, out IntPtr device, out int featureLevel, out IntPtr context);
        }
    }
}
