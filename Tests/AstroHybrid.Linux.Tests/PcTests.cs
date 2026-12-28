using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Linux;
using Xunit;

namespace AstroHybrid.Linux.Tests;

public sealed class PcTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("astroport-pc-").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private void Connector(string name, string status, string modes)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;
        File.WriteAllText(Path.Combine(folder, "status"), status + "\n");
        File.WriteAllText(Path.Combine(folder, "modes"), modes);
    }

    private HardwareInfo Screen()
    {
        var pc = new HardwareInfo();
        LinuxPc.Screen(pc, _folder);
        return pc;
    }

    [Fact]
    public void OnlyTheConnectedDisplaysCount()
    {
        Connector("card0-eDP-1", "connected", "2560x1440\n1920x1080\n");
        Connector("card0-HDMI-A-1", "disconnected", "1920x1200\n");
        Assert.Equal((2560, 1440), (Screen().ScreenWidth, Screen().ScreenHeight));
        Assert.DoesNotContain((1920, 1200), Screen().DisplaySizes);
        Connector("card1-DP-1", "connected", "3440x1440\n1920x1200\nnonsense\n");
        Assert.Equal((3440, 1440), (Screen().ScreenWidth, Screen().ScreenHeight));
        Assert.Contains((1920, 1200), Screen().DisplaySizes);
    }

    [Fact]
    public void APcWithoutThatListKeepsTheUsualSize()
    {
        var pc = new HardwareInfo();
        var usual = (pc.ScreenWidth, pc.ScreenHeight);
        LinuxPc.Screen(pc, Path.Combine(_folder, "missing"));
        Assert.Equal(usual, (pc.ScreenWidth, pc.ScreenHeight));
    }

    [Fact]
    public void TheControllersAreFoundOnceAndByTheirKind()
    {
        var list = Path.Combine(_folder, "devices");
        File.WriteAllText(list, """
            I: Bus=0003 Vendor=046d Product=c52b Version=0111
            N: Name="Logitech Mouse"
            H: Handlers=mouse0 event4

            I: Bus=0005 Vendor=054c Product=0ce6 Version=8100
            N: Name="DualSense Wireless Controller"
            H: Handlers=event20 js0

            I: Bus=0005 Vendor=054c Product=0ce6 Version=8100
            N: Name="DualSense Wireless Controller Motion Sensors"
            H: Handlers=event21 js1

            I: Bus=0003 Vendor=045e Product=028e Version=0114
            N: Name="Microsoft X-Box 360 pad"
            H: Handlers=event22 js2

            """);
        var pads = LinuxPc.Pads(list);
        Assert.Equal(["DualSense", "Xbox"], pads.Select(p => p.Type));
        Assert.True(pads[0].HasTriggerEffects);
    }

    [Fact]
    public void TheSoundOutputsAreReadWithTheirNames()
    {
        var sinks = LinuxPc.SinksIn("Sink #46\n\tState: RUNNING\n\tName: alsa_output.pci-0000_0a.analog-stereo\n\tDescription: Built-in Audio Analog Stereo\n\tProperties:\n\t\tdevice.description = \"x\"\nSink #47\n\tName: alsa_output.usb-DAC\n\tDescription: USB DAC\n");
        Assert.Equal([("alsa_output.pci-0000_0a.analog-stereo", "Built-in Audio Analog Stereo"), ("alsa_output.usb-DAC", "USB DAC")], sinks);
        Assert.Empty(LinuxPc.SinksIn(""));
    }

    /// <summary>The size of the picture is not the size of the window: a 16:10 one shows 16:9 between bars (#625).</summary>
    [Fact]
    public void SixteenByTenDoesNotStretchThePicture()
    {
        var display = LinuxGame.DisplayArguments(new LinuxSettings { Width = 1920, Height = 1200 });
        Assert.Equal(("1920", "1080"), (display[2], display[5]));
    }

    [Fact]
    public void WithoutDlssTheBestIsTheGamesOwn()
    {
        if (OperatingSystem.IsWindows()) return;
        Assert.Equal(0, HardwareDetector.RecommendUpscaler(new HardwareInfo(), 1, true));
    }
}
