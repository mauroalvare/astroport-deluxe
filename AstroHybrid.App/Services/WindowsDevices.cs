using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AstroHybrid.App.Services
{
    // Devices as Windows' own registry lists them. It answers in a millisecond where WMI took hundreds, and it
    // still works with the WMI service off.
    internal static class WindowsDevices
    {
        public const string DisplayClass = "{4d36e968-e325-11ce-bfc1-08002be10318}";
        public const string HidClass = "{745a17a0-74d3-11d0-b6fe-00a0c90f57da}";

        internal sealed class Device
        {
            public string Id = "";            // PCI\VEN_10DE&DEV_2C05&...\...
            public string Name = "";
            public string DriverVersion = "";
            public string Provider = "";
            public string[] HardwareIds = Array.Empty<string>();
            public long MemoryBytes;
        }

        private const uint FilterPresent = 0x100, FilterClass = 0x200;

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint length, uint flags);

        // Connected devices of one class, in Windows' order. Never throws: an empty list when it cannot be read.
        public static List<Device> Present(string classGuid)
        {
            var found = new List<Device>();
            try
            {
                const uint flags = FilterPresent | FilterClass;
                if (CM_Get_Device_ID_List_SizeW(out var length, classGuid, flags) != 0 || length <= 1) return found;
                var buffer = new char[length];
                if (CM_Get_Device_ID_ListW(classGuid, buffer, length, flags) != 0) return found;
                foreach (var id in new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var device = Read(id);
                    if (device != null) found.Add(device);
                }
            }
            catch { }
            return found;
        }

        private static Device? Read(string id)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id);
                if (key == null) return null;
                var device = new Device
                {
                    Id = id,
                    Name = Text(key.GetValue("FriendlyName")),
                    HardwareIds = key.GetValue("HardwareID") as string[] ?? Array.Empty<string>()
                };
                if (key.GetValue("Driver") is string driver && driver.Length > 0)
                {
                    using var software = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driver);
                    var description = Text(software?.GetValue("DriverDesc"));
                    if (description.Length > 0) device.Name = description;
                    device.DriverVersion = Text(software?.GetValue("DriverVersion"));
                    device.Provider = Text(software?.GetValue("ProviderName"));
                    var memory = software?.GetValue("HardwareInformation.qwMemorySize");
                    device.MemoryBytes = memory is long bytes ? bytes
                        : memory is byte[] raw && raw.Length >= 8 ? BitConverter.ToInt64(raw, 0) : 0;
                }
                if (device.Name.Length == 0) device.Name = Text(key.GetValue("DeviceDesc"));
                return device;
            }
            catch
            {
                return null;
            }
        }

        // "@oem12.inf,%name%;Real name" keeps only the readable part.
        private static string Text(object? value)
        {
            var text = (value as string ?? "").Trim();
            return text.StartsWith("@", StringComparison.Ordinal) && text.IndexOf(';') >= 0
                ? text.Substring(text.LastIndexOf(';') + 1).Trim() : text;
        }

        // Game controllers say so in their hardware IDs: usage page 1, usage 4 (joystick) or 5 (gamepad).
        public static bool IsGameController(Device device)
        {
            foreach (var id in device.HardwareIds)
            {
                if (id.IndexOf("UP:0001_U:0004", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    id.IndexOf("UP:0001_U:0005", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        public static (string Name, int Threads) Processor()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                var name = Text(key?.GetValue("ProcessorNameString"));
                if (name.Length > 0) return (name, Environment.ProcessorCount);
            }
            catch { }
            return (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unknown CPU", Environment.ProcessorCount);
        }
    }

    // Where this program is: Assembly.Location is empty in a natively compiled program.
    internal static class AppPath
    {
        private static string? _executable;

        public static string Executable
        {
            get
            {
                if (_executable != null) return _executable;
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                return _executable = process.MainModule?.FileName ?? "";
            }
        }

        public static string Directory => System.IO.Path.GetDirectoryName(Executable) ?? "";
    }
}
