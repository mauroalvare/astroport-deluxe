using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AstroHybrid.App.Services
{
    // Reads the displays' HDR state and luminance with DXGI (IDXGIOutput6::GetDesc1), the values Windows HDR
    // Calibration also updates. The game opens on the primary display, so that is the one HDR decisions use.
    public static class HdrDisplay
    {
        public static HdrDisplayInfo? Primary()
        {
            try
            {
                foreach (var display in Query())
                {
                    if (display.IsPrimary) return display;
                }
            }
            catch (Exception)
            {
                // No DXGI 1.6 (older Windows) or no output: HDR stays unavailable, SDR as before.
            }
            return null;
        }

        // Calls go through the vtables (dxgi.h order): a natively compiled program has no built-in COM support.
        public static unsafe IReadOnlyList<HdrDisplayInfo> Query()
        {
            var result = new List<HdrDisplayInfo>();
            var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            var output6Id = new Guid("068346e8-aaec-4b84-add7-137f513f77a1");
            IntPtr factory;
            if (CreateDXGIFactory1(&factoryId, &factory) != 0 || factory == IntPtr.Zero) return result;
            try
            {
                IntPtr adapter;
                for (uint a = 0; ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(factory, 12))(factory, a, &adapter) == 0; a++)
                {
                    try
                    {
                        IntPtr output;
                        for (uint o = 0; ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(adapter, 7))(adapter, o, &output) == 0; o++)
                        {
                            IntPtr output6 = IntPtr.Zero;
                            try
                            {
                                if (((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Slot(output, 0))(output, &output6Id, &output6) != 0) continue;
                                DxgiOutputDesc1 desc;
                                if (((delegate* unmanaged[Stdcall]<IntPtr, DxgiOutputDesc1*, int>)Slot(output6, 27))(output6, &desc) != 0 ||
                                    desc.AttachedToDesktop == 0) continue;
                                result.Add(new HdrDisplayInfo
                                {
                                    DeviceName = new string(desc.DeviceName),
                                    IsPrimary = desc.Left == 0 && desc.Top == 0,
                                    HdrOn = desc.ColorSpace == DxgiColorSpaceRgbFullG2084NoneP2020,
                                    MaxLuminance = desc.MaxLuminance,
                                    MinLuminance = desc.MinLuminance,
                                    MaxFullFrameLuminance = desc.MaxFullFrameLuminance,
                                    Left = desc.Left,
                                    Top = desc.Top,
                                    Width = desc.Right - desc.Left,
                                    Height = desc.Bottom - desc.Top,
                                });
                            }
                            finally
                            {
                                if (output6 != IntPtr.Zero) Marshal.Release(output6);
                                Marshal.Release(output);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.Release(adapter);
                    }
                }
            }
            finally
            {
                Marshal.Release(factory);
            }
            return result;
        }

        internal static IntPtr Slot(IntPtr instance, int index) =>
            Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), index * IntPtr.Size);

        // Windows Auto HDR for the game's executables: the global switch in DirectXUserGlobalSettings and a
        // per-application override under UserGpuPreferences ("AutoHDREnable=..." in both). Auto HDR only
        // converts DirectX 11/12 SDR swapchains, but the launcher warns before it could stack on native HDR.
        public static bool AutoHdrForGame(IEnumerable<string> executablePaths)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                if (key == null) return false;
                foreach (var path in executablePaths)
                {
                    var own = AutoHdrValue(key.GetValue(path) as string);
                    if (own.HasValue) return own.Value;
                }
                return AutoHdrValue(key.GetValue("DirectXUserGlobalSettings") as string) ?? false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // "AutoHDREnable=<n>;" with any nonzero n (Windows has written 1 and larger flag values) means on.
        internal static bool? AutoHdrValue(string? settings)
        {
            if (string.IsNullOrEmpty(settings)) return null;
            foreach (var part in settings!.Split(';'))
            {
                var pair = part.Split('=');
                if (pair.Length == 2 && pair[0].Trim().Equals("AutoHDREnable", StringComparison.OrdinalIgnoreCase))
                    return long.TryParse(pair[1].Trim(), out var value) ? value != 0 : (bool?)null;
            }
            return null;
        }

        private const int DxgiColorSpaceRgbFullG2084NoneP2020 = 12;

        [DllImport("dxgi.dll", ExactSpelling = true)]
        private static extern unsafe int CreateDXGIFactory1(Guid* riid, IntPtr* factory);

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct DxgiOutputDesc1
        {
            public fixed char DeviceName[32];
            public int Left, Top, Right, Bottom;
            public int AttachedToDesktop;
            public int Rotation;
            public IntPtr Monitor;
            public uint BitsPerColor;
            public int ColorSpace;
            public float RedX, RedY, GreenX, GreenY, BlueX, BlueY, WhiteX, WhiteY;
            public float MinLuminance;
            public float MaxLuminance;
            public float MaxFullFrameLuminance;
        }
    }
}
