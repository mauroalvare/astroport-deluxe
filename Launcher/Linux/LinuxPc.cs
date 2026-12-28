using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;

namespace Astroport.Linux;

/// <summary>This PC as Linux describes it: the kernel's own files and Vulkan. Nothing else has to be installed.</summary>
internal static class LinuxPc
{
    public static HardwareInfo Read()
    {
        var pc = new HardwareInfo();
        // In the order the renderer counts them, which is what the choice of a card is saved as.
        foreach (var card in VulkanDevices.Enumerate())
            pc.Gpus.Add(new GpuAdapter
            {
                Name = card.Name, Vendor = card.Vendor, IsDiscrete = card.IsDiscrete, IsIntegrated = !card.IsDiscrete, VramMb = card.VramMb,
                RtxSeries = HardwareDetector.NvidiaRtxSeries(card.Name), SupportsMeshShaders = card.MeshShaders, SupportsReflex = card.LowLatency,
            });
        Screen(pc);
        foreach (var line in Lines("/proc/cpuinfo")) if (line.StartsWith("model name", StringComparison.Ordinal)) { pc.CpuName = line[(line.IndexOf(':') + 1)..].Trim(); break; }
        foreach (var line in Lines("/proc/meminfo"))
            if (line.StartsWith("MemTotal:", StringComparison.Ordinal) && line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, var kb, ..] && long.TryParse(kb, CultureInfo.InvariantCulture, out var size)) { pc.RamGb = (int)Math.Round(size / 1048576.0); break; }
        return pc;
    }

    /// <summary>The connected displays and their modes, which X11 and Wayland share. The first mode of each is its own size.</summary>
    internal static void Screen(HardwareInfo pc, string drm = "/sys/class/drm")
    {
        try
        {
            if (!Directory.Exists(drm)) return;
            long most = 0;
            foreach (var connector in Directory.GetDirectories(drm, "card*-*").Order(StringComparer.Ordinal))
            {
                if (Lines(Path.Combine(connector, "status")).FirstOrDefault()?.Trim() != "connected") continue;
                var sizes = Lines(Path.Combine(connector, "modes")).Select(m => m.Trim().Split('x'))
                    .Where(m => m.Length == 2 && int.TryParse(m[0], out _) && int.TryParse(m[1], out _)).Select(m => (Width: int.Parse(m[0]), Height: int.Parse(m[1]))).ToArray();
                pc.DisplaySizes.UnionWith(sizes);
                if (sizes.Length == 0 || (long)sizes[0].Width * sizes[0].Height <= most) continue;
                most = (long)sizes[0].Width * sizes[0].Height;
                (pc.ScreenWidth, pc.ScreenHeight) = sizes[0];
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // a display unplugged meanwhile
    }

    private static string[] Lines(string file)
    {
        try { return File.Exists(file) ? File.ReadAllLines(file) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>The controllers among the input devices. Each block of the kernel's list is one device.</summary>
    public static List<ControllerInfo> Pads(string list = "/proc/bus/input/devices")
    {
        var found = new List<ControllerInfo>();
        string name = "", vendor = "";
        foreach (var line in Lines(list).Append(""))
        {
            if (line.StartsWith("I:", StringComparison.Ordinal)) vendor = line;
            else if (line.StartsWith("N: Name=", StringComparison.Ordinal)) name = line[8..].Trim('"');
            else if (line.StartsWith("H: Handlers=", StringComparison.Ordinal) && line[12..].Split(' ').Any(h => h.StartsWith("js", StringComparison.Ordinal)))
            {
                var type = TypeOf(name, vendor);
                // The motion sensors of a controller are a device of their own with the same name in front.
                if (name.EndsWith("Motion Sensors", StringComparison.Ordinal) || name.EndsWith("Touchpad", StringComparison.Ordinal) || found.Any(f => f.Name == name)) continue;
                found.Add(new ControllerInfo
                {
                    Name = name, Type = type, HasMotionSensors = type is "DualSense" or "DualShock 4" or "Switch Pro", HasHaptics = type != "Generic", HasTriggerEffects = type == "DualSense",
                });
            }
            else if (line.Length == 0) name = vendor = "";
        }
        return found;
    }

    private static string TypeOf(string name, string ids)
    {
        bool Has(string s) => name.Contains(s, StringComparison.OrdinalIgnoreCase);
        bool Is(string vendor, params string[] products) => ids.Contains("Vendor=" + vendor, StringComparison.OrdinalIgnoreCase) && (products.Length == 0 || products.Any(p => ids.Contains("Product=" + p, StringComparison.OrdinalIgnoreCase)));
        if (Has("DualSense") || Is("054c", "0ce6", "0df2")) return "DualSense";
        if (Has("DualShock") || Has("PLAYSTATION") || Is("054c")) return "DualShock 4";
        if (Has("Switch") || Has("Nintendo") || Is("057e")) return "Switch Pro";
        if (Has("Xbox") || Has("X-Box") || Is("045e")) return "Xbox";
        return "Generic";
    }

    /// <summary>The sound outputs: what the sound server calls them and what the player reads. Empty without pactl.</summary>
    public static IReadOnlyList<(string Name, string Label)> Sinks()
    {
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo("pactl") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            start.ArgumentList.Add("list");
            start.ArgumentList.Add("sinks");
            start.Environment["LC_ALL"] = "C";
            using var pactl = System.Diagnostics.Process.Start(start)!;
            pactl.ErrorDataReceived += (_, _) => { };
            pactl.BeginErrorReadLine();
            var said = pactl.StandardOutput.ReadToEnd();
            pactl.WaitForExit(2000);
            return SinksIn(said);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return []; }
    }

    internal static List<(string Name, string Label)> SinksIn(string said)
    {
        var sinks = new List<(string, string)>();
        var name = "";
        foreach (var line in said.Split('\n').Select(l => l.Trim()))
        {
            if (line.StartsWith("Name: ", StringComparison.Ordinal)) name = line[6..];
            else if (name.Length > 0 && line.StartsWith("Description: ", StringComparison.Ordinal)) { sinks.Add((name, line[13..])); name = ""; }
        }
        return sinks;
    }
}
