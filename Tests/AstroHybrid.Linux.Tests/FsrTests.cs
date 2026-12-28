using System.Text;
using Astroport.Linux;
using Xunit;

namespace AstroHybrid.Linux.Tests;

public sealed class FsrTests : IDisposable
{
    private const string Three = "Build/fsr3/libamd_fidelityfx_fsr3_vk.so";
    private static readonly VulkanDevices.DeviceCapabilities New = Installation.Card with { Name = "AMD Radeon RX 9070 XT", HasCooperativeMatrix = true, HasShaderFloat8 = true };
    private readonly Installation _here = new([0xC3]);
    public void Dispose() => _here.Dispose();

    private void Four(bool assets = true)
    {
        _here.Library("Build/RunHybrid/fsr4/libamd_fidelityfx_loader_vk.so");
        _here.Library("Build/RunHybrid/fsr4/libamd_fidelityfx_upscaler_vk.so");
        if (assets) _here.Library("Build/RunHybrid/fsr4/assets/model.bin");
    }

    [Fact]
    public void ARendererWithoutFsrOffersNone()
    {
        _here.Runtime(false);
        var found = _here.Game().InspectFsr();
        Assert.False(found.RuntimeSupported);
        Assert.Equal(FsrProviderState.RuntimeUnsupported, found.Fsr3.State);
        Assert.Contains("kyty_gpu.so", found.RuntimeMessage);
    }

    [Fact]
    public void TheFsrOfThePackageIsFoundAndTheOneOfTheGameComesFirst()
    {
        var game = _here.Game();
        Assert.True(game.InspectFsr().Fsr3.Ready);
        Assert.Equal(Path.Combine(_here.Root, "Build", "fsr3"), game.InspectFsr().Fsr3.DirectoryPath);
        Assert.Equal(FsrProviderState.Missing, game.InspectFsr().Fsr4.State);
        var own = _here.Library("Build/RunHybrid/fsr3/libamd_fidelityfx_fsr3_vk.so");
        Assert.Equal(Path.GetFullPath(own), game.InspectFsr().Fsr3.DirectoryPath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MZ this is a library of Windows")]
    public void WhatIsNotALinuxLibraryIsRefused(string content)
    {
        _here.Library(Three, Encoding.ASCII.GetBytes(content));
        Assert.Equal(FsrProviderState.InvalidLibrary, _here.Game().InspectFsr().Fsr3.State);
    }

    [Fact]
    public void ALibraryThatDoesNotLoadSaysWhy()
    {
        var game = _here.Game();
        game.FsrLoaderProbeOverride = _ => (false, "missing FFX exports: ffxDispatch");
        var three = game.InspectFsr().Fsr3;
        Assert.Equal(FsrProviderState.InvalidLibrary, three.State);
        Assert.Contains("ffxDispatch", three.Message);
    }

    /// <summary>What people had when they wrote #393.</summary>
    [Fact]
    public void AnIncompleteFsr4SaysWhatIsMissing()
    {
        _here.Library("Build/RunHybrid/fsr4/amd_fidelityfx_upscaler_vk.so");
        var four = _here.Game(New).InspectFsr().Fsr4;
        Assert.Equal(FsrProviderState.Incomplete, four.State);
        foreach (var name in new[] { "amd_fidelityfx_upscaler_vk.so", "libamd_fidelityfx_loader_vk.so", "assets/" }) Assert.Contains(name, four.Message);
        Four(assets: false);
        Assert.Equal(FsrProviderState.Incomplete, _here.Game(New).InspectFsr().Fsr4.State);
    }

    [Fact]
    public void Fsr4NeedsACardThatRunsIt()
    {
        Four();
        Assert.Equal("fsr4", _here.Game(New).NewestFsr(-1));
        var found = _here.Game().InspectFsr();
        Assert.True(found.Fsr3.Ready);
        Assert.Equal(FsrProviderState.DeviceIncompatible, found.Fsr4.State);
        Assert.Contains("VK_KHR_cooperative_matrix", found.Fsr4.Message);
        Assert.Contains("VK_EXT_shader_float8", found.Fsr4.Message);
        Assert.Equal("fsr3", _here.Game().NewestFsr(-1));
        Assert.Null(_here.Game(VulkanDevices.DeviceCapabilities.Unavailable("No Vulkan ICD")).NewestFsr(-1));
    }
}
