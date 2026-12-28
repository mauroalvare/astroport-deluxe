using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Astroport.Input;

/// <summary>
/// Listens to the controllers while the launcher is in front, and lets go of all of them when the game opens. It reads each one
/// directly instead of through Windows' old joystick service, which can take the program down with it (#514).
/// </summary>
internal sealed partial class PadReader : IDisposable
{
    /// <summary>A button went down, or a direction repeats while it is held. True when the controller is a PlayStation one.</summary>
    public event Action<PadKeys, bool>? Pressed;

    private readonly ManualResetEventSlim _on = new(false);
    private readonly object _gate = new();
    private readonly Dictionary<string, Device> _devices = [];
    private volatile bool _over;
    private Thread? _thread;

    public void Listen(bool on)
    {
        if (on && _thread is null)
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "Controllers", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }
        if (on) { _on.Set(); return; }
        _on.Reset();
        lock (_gate) { foreach (var device in _devices.Values) device.Close(); _devices.Clear(); }
    }

    public void Dispose() { _over = true; Listen(false); _on.Set(); }

    private void Loop()
    {
        var clock = Stopwatch.StartNew();
        var slots = new bool[4];
        long look = 0, repeat = 0;
        var before = PadKeys.None;
        const PadKeys ways = PadKeys.Up | PadKeys.Down | PadKeys.Left | PadKeys.Right;
        while (true)
        {
            if (!_on.IsSet) { _on.Wait(); before = (PadKeys)~0; look = 0; } // what was held on the way back is not a press
            if (_over) return;
            var now = clock.ElapsedMilliseconds;
            var every = now >= look;
            if (every) { look = now + 2500; try { Look(); } catch (Exception ex) { Log.Write("controllers: " + ex.Message); } }
            var keys = PadKeys.None;
            var sony = false;
            if (OperatingSystem.IsWindows())
                for (uint i = 0; i < 4; i++)
                {
                    if (!slots[i] && !every) continue; // asking for one that is not there is slow
                    slots[i] = State(i, out var state);
                    if (slots[i]) keys |= PadReports.Xbox(state.Buttons, state.LeftX, state.LeftY);
                }
            lock (_gate) foreach (var device in _devices.Values) { keys |= device.Keys; sony |= device.Sony && device.Keys != 0; }
            var fresh = keys & ~before;
            if (fresh != 0)
            {
                repeat = now + 420;
                foreach (var key in Enum.GetValues<PadKeys>()) if (key != 0 && (fresh & key) != 0) Pressed?.Invoke(key, sony);
            }
            else if ((keys & ways) != 0 && now >= repeat)
            {
                repeat = now + 95;
                foreach (var key in Enum.GetValues<PadKeys>()) if ((keys & ways & key) != 0) Pressed?.Invoke(key, sony);
            }
            before = keys;
            Thread.Sleep(8);
        }
    }

    private void Look()
    {
        var found = OperatingSystem.IsWindows() ? Hid() : Joysticks();
        lock (_gate)
        {
            foreach (var gone in _devices.Where(d => d.Value.Done || !found.Any(f => f.Path == d.Key)).ToArray()) { gone.Value.Close(); _devices.Remove(gone.Key); }
            if (!_on.IsSet) return;
            foreach (var (path, vendor, product) in found)
                if (!_devices.ContainsKey(path)) _devices[path] = new Device(path, vendor, product);
        }
    }

    /// <summary>One controller and the thread that waits for its reports.</summary>
    private sealed class Device
    {
        private readonly nint _handle = -1;
        private readonly FileStream? _file;
        public volatile PadKeys Keys;
        public volatile bool Done;
        public bool Sony { get; }

        public Device(string path, ushort vendor, ushort product)
        {
            Sony = vendor == 0x054C;
            if (OperatingSystem.IsWindows())
            {
                _handle = CreateFileW(path, 0x80000000, 3, 0, 3, 0, 0);
                if (_handle == -1) { Done = true; return; }
                Start(() =>
                {
                    var report = new byte[1024];
                    while (ReadFile(_handle, report, report.Length, out var length, 0))
                        if (PadReports.Read(vendor, product, report.AsSpan(0, length)) is { } keys) Keys = keys;
                });
            }
            else
            {
                try { _file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 0); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Done = true; return; }
                Start(() =>
                {
                    var e = new byte[8];
                    int x = 0, y = 0, hx = 0, hy = 0; var held = PadKeys.None;
                    while (_file.ReadAtLeast(e, 8, false) == 8)
                    {
                        var value = BitConverter.ToInt16(e, 4);
                        if ((e[6] & 0x7F) == 2)
                            switch (e[7]) { case 0: x = value; break; case 1: y = value; break; case 6: hx = value; break; case 7: hy = value; break; }
                        else if ((e[6] & 0x7F) == 1)
                        {
                            var key = Sony ? e[7] switch { 0 => PadKeys.Accept, 1 => PadKeys.Back, 3 => PadKeys.Restore, 4 => PadKeys.Previous, 5 => PadKeys.Next, 9 => PadKeys.Start, _ => PadKeys.None }
                                : e[7] switch { 0 => PadKeys.Accept, 1 => PadKeys.Back, 2 => PadKeys.Restore, 4 => PadKeys.Previous, 5 => PadKeys.Next, 7 => PadKeys.Start, _ => PadKeys.None };
                            held = value != 0 ? held | key : held & ~key;
                        }
                        Keys = held | PadReports.Stick(x / 32767.0, y / 32767.0) | PadReports.Stick(hx / 32767.0, hy / 32767.0);
                    }
                });
            }
        }

        private void Start(Action read) => new Thread(() => { try { read(); } catch (Exception ex) when (ex is IOException or ObjectDisposedException) { } Keys = PadKeys.None; Done = true; }) { IsBackground = true, Name = "Controller" }.Start();

        public void Close()
        {
            Keys = PadKeys.None;
            _file?.Dispose();
            if (_handle == -1) return;
            CancelIoEx(_handle, 0);
            // The reading thread leaves by itself; the handle is closed once it has.
            var handle = _handle;
            _ = Task.Run(async () => { for (var i = 0; i < 100 && !Done; i++) await Task.Delay(10); CloseHandle(handle); });
        }
    }

    private static List<(string Path, ushort Vendor, ushort Product)> Joysticks()
    {
        var list = new List<(string, ushort, ushort)>();
        if (!Directory.Exists("/dev/input")) return list;
        foreach (var path in Directory.GetFiles("/dev/input", "js*"))
        {
            var about = $"/sys/class/input/{Path.GetFileName(path)}/device/id/";
            ushort Id(string name) { try { return Convert.ToUInt16(File.ReadAllText(about + name).Trim(), 16); } catch (Exception) { return 0; } }
            list.Add((path, Id("vendor"), Id("product")));
        }
        return list;
    }

    // "\\?\hid#vid_054c&pid_0ce6&mi_03#..." by cable, "...{00001124-...}_vid&0002054c_pid&0ce6#..." by Bluetooth.
    [GeneratedRegex(@"vid[_&](?:000[0-9])?(054c|057e)[_&]pid[_&]([0-9a-f]{4})", RegexOptions.IgnoreCase)] private static partial Regex Ids();

    private static unsafe List<(string Path, ushort Vendor, ushort Product)> Hid()
    {
        var list = new List<(string, ushort, ushort)>();
        HidD_GetHidGuid(out var kind);
        var set = SetupDiGetClassDevsW(ref kind, 0, 0, 0x12);
        if (set == -1) return list;
        try
        {
            var item = new InterfaceData { Size = sizeof(InterfaceData) };
            Span<byte> detail = stackalloc byte[2048];
            for (var i = 0; SetupDiEnumDeviceInterfaces(set, 0, ref kind, i, ref item); i++)
            {
                fixed (byte* p = detail)
                {
                    *(int*)p = 8;
                    if (!SetupDiGetDeviceInterfaceDetailW(set, ref item, p, detail.Length, out _, 0)) continue;
                    var path = new string((char*)(p + 4));
                    if (Ids().Match(path) is not { Success: true } ids) continue;
                    var (vendor, product) = (Convert.ToUInt16(ids.Groups[1].Value, 16), Convert.ToUInt16(ids.Groups[2].Value, 16));
                    if (vendor == 0x054C ? product is 0x0CE6 or 0x0DF2 or 0x05C4 or 0x09CC : product is 0x2009 or 0x2069) list.Add((path, vendor, product));
                }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    private static bool State(uint slot, out XInputState state)
    {
        state = default;
        try { return XInputGetState(slot, out state) == 0; }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return false; }
    }

    [StructLayout(LayoutKind.Sequential)] private struct InterfaceData { public int Size; public Guid Kind; public int Flags; public nint Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct XInputState { public uint Packet; public ushort Buttons; public byte LeftTrigger, RightTrigger; public short LeftX, LeftY, RightX, RightY; }

    [DllImport("xinput1_4.dll")] private static extern uint XInputGetState(uint slot, out XInputState state);
    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("setupapi.dll")] private static extern nint SetupDiGetClassDevsW(ref Guid kind, nint enumerator, nint owner, uint flags);
    [DllImport("setupapi.dll")] private static extern bool SetupDiEnumDeviceInterfaces(nint set, nint device, ref Guid kind, int index, ref InterfaceData item);
    [DllImport("setupapi.dll")] private static extern unsafe bool SetupDiGetDeviceInterfaceDetailW(nint set, ref InterfaceData item, byte* detail, int size, out int needed, nint device);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateFileW(string path, uint access, uint share, nint security, uint how, uint flags, nint template);
    [DllImport("kernel32.dll")] private static extern bool ReadFile(nint file, byte[] buffer, int size, out int read, nint overlapped);
    [DllImport("kernel32.dll")] private static extern bool CancelIoEx(nint file, nint overlapped);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
}
