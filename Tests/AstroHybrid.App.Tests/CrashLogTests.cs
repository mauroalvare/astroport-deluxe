using System;
using System.IO;
using System.Text;
using Astroport;
using Xunit;

namespace AstroHybrid.App.Tests
{
    public sealed class CrashLogTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "AstroHybrid-crashlog-" + Guid.NewGuid().ToString("N"));
        private readonly Session _session;

        public CrashLogTests()
        {
            Directory.CreateDirectory(Path.Combine(_root, "Logs"));
            _session = new Session(_root);
        }

        [Fact]
        public void SmallLogIsReadInFull()
        {
            var path = Path.Combine(_root, "small.log");
            const string message = "startup\nErrorDeviceLost\n";
            File.WriteAllText(path, message);
            Assert.Equal(message, Troubles.Sample(path));
        }

        [Fact]
        public void GuestCommitFailureDoesNotBlameTheCard()
        {
            var trouble = Troubles.FromLog("could not reserve 13824 MB for guest direct memory. Windows commits this up front", null)!;
            Assert.Contains("paging file", trouble.Then.English);
            Assert.DoesNotContain("card", trouble.What.English + trouble.Then.English);
        }

        [Fact]
        public void BenignMeshShaderCapabilityLineIsNotATrouble() =>
            Assert.Null(Troubles.FromLog("VK_EXT_mesh_shader supported\nnormal startup\n", null));

        [Fact]
        public void MissingMeshShadersSaysWhichCardsWork()
        {
            var log = "This game draws with mesh (NGG) shaders, which need the Vulkan extension VK_EXT_mesh_shader with its meshShader feature. The GPU \"NVIDIA GeForce GTX 1080\" does not support it.";
            var trouble = Troubles.FromLog(log, null)!;
            Assert.Contains("cannot run the game", trouble.What.English);
            Assert.Contains("GTX 16", trouble.Then.English);
            Assert.Equal(Remedy.Graphics, trouble.Remedy);
        }

        [Fact]
        public void DeviceLostKeepsTheLikelyHangForTheReport()
        {
            var log = "--- Device loss: submission/wait tick=12878, KYTY_DEVICE_FAULT_DIAGNOSTICS=0 ---\nlikely hang #34275788 DrawIndex submit=59996\nMasterSemaphore: wait for tick 12878 failed: ErrorDeviceLost";
            var trouble = Troubles.FromLog(log, null)!;
            Assert.Contains("stopped answering", trouble.What.English);
            Assert.Contains("DrawIndex submit=59996", trouble.Technical);
        }

        [Theory]
        [InlineData("AstroBot-Fixed1080p.exe", true)]
        [InlineData("AstroBot-NonRT-SoftAssert-Fixed1080p.exe", true)]
        [InlineData("AstroBot-Fixed4K.exe", true)]
        [InlineData("AstroBot.exe", false)]
        public void DeviceLostMentionsTheFixedResolutionOnlyWhenItIsOn(string exe, bool mentioned)
        {
            var log = "ARGS: X:\\Games\\Build\\RunHybrid\\" + exe + " -package -sequence product\nMasterSemaphore: wait for tick 33841 failed: ErrorDeviceLost";
            Assert.Equal(mentioned, Troubles.FromLog(log, null)!.Then.English.Contains("resolution in the scene"));
        }

        [Fact]
        public void WhatTheRendererCannotDoIsKeptForTheReport()
        {
            var trouble = Troubles.FromLog("--- Fatal Error ---\nNot implemented (m_draw_indirect_args_base_addr == 0) in C:\\kyty\\src\\graphics\\guest_gpu\\graphicsRun.cpp:2761\n", null)!;
            Assert.Contains("m_draw_indirect_args_base_addr == 0", trouble.Technical);
            Assert.Contains("graphicsRun.cpp:2761", trouble.Technical);
        }

        [Fact]
        public void AudioPropagationErrorIsDiagnosed()
        {
            var trouble = Troubles.FromLog("ASSERT: AudioPropagationContext.cpp:43\nsceAudioPropagationSystemQueryMemory failed : 0x8a700001\n", null)!;
            Assert.Contains("0x8a700001", trouble.Technical);
            Assert.Contains("sound", trouble.What.English);
        }

        [Fact]
        public void GenericFatalCrashHeaderIsKeptForTheReport()
        {
            var log = "FATAL: unhandled exception 0xc0000005 on thread 4828 'Havok Worker'\n  rip 0x0000000000f5f8c3 AstroBot-NonRT-SoftAssert.exe+0xb6f8c3\n  read of 0x000000000000000c\n  thread 1234 'Havok Worker': rip 0x7ff8 ntdll\n";
            var trouble = Troubles.FromLog(log, null)!;
            Assert.Contains("Havok Worker", trouble.Technical);
            Assert.Contains("+0xb6f8c3", trouble.Technical);
            Assert.Contains("read of 0x000000000000000c", trouble.Technical);
        }

        [Theory]
        [InlineData("ErrorOutOfDeviceMemory", "ran out of memory")]
        [InlineData("ErrorDeviceLost", "stopped answering")]
        public void ConcreteFailureTakesPriorityOverCapabilityNames(string failure, string expected) =>
            Assert.Contains(expected, Troubles.FromLog("VK_EXT_mesh_shader supported\n" + failure, null)!.What.English);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LargeLogKeepsItsStartAndItsEnd(bool utf16)
        {
            var path = Path.Combine(_root, "large.log");
            Encoding encoding = utf16 ? Encoding.Unicode : new UTF8Encoding(false);
            File.WriteAllText(path, "startup marker\n" + new string('x', 400000) + "\nMIDDLE_SENTINEL\n" + new string('y', 400000) + "\nErrorDeviceLost\n", encoding);
            var sample = Troubles.Sample(path);
            Assert.Contains("startup marker", sample);
            Assert.Contains("ErrorDeviceLost", sample);
            Assert.DoesNotContain("MIDDLE_SENTINEL", sample);
            Assert.True(sample.Length < 300000);
        }

        [Fact]
        public void AnOldLogIsNotBlamedForThisStopAndStaysForTheReport()
        {
            var started = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            var error = Write("hybrid-run.err.log", "previous session\nvk::DeviceLostError: ErrorDeviceLost\n", started.AddMinutes(-5));
            Write("hybrid-run.out.log", "previous session\nVK_ERROR_DEVICE_LOST\n", started.AddMinutes(-5));

            var trouble = Troubles.Exit(_session, -1073741819, started);
            Assert.Contains("-1073741819 (0xC0000005)", trouble.Technical);
            Assert.Equal("The game stopped", trouble.What.English);
            Assert.Contains("ErrorDeviceLost", File.ReadAllText(error));
            Assert.Equal(started.AddMinutes(-5), File.GetLastWriteTimeUtc(error));
        }

        [Fact]
        public void TheLogOfThisRunWinsOverAnOlderOne()
        {
            var started = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            Write("hybrid-run.err.log", "older crash\nErrorDeviceLost\n", started.AddMinutes(-5));
            Write("hybrid-run.out.log", "current attempt\nvk::OutOfDeviceMemoryError: ErrorOutOfDeviceMemory\n", started.AddSeconds(2));
            var memory = Troubles.Exit(_session, 321, started);
            Assert.StartsWith("321 ", memory.Technical);
            Assert.Contains("ran out of memory", memory.What.English);

            Write("hybrid-run.err.log", "terminate called after throwing an instance of 'std::runtime_error'\n  what():  sceSampleNotImplemented not implemented\n", started.AddSeconds(2));
            var missing = Troubles.Exit(_session, 321, started);
            Assert.StartsWith("321 ", missing.Technical);
            Assert.Contains("sceSampleNotImplemented", missing.Technical);
        }

        private string Write(string name, string text, DateTime when)
        {
            var path = Path.Combine(_root, "Logs", name);
            File.WriteAllText(path, text);
            File.SetLastWriteTimeUtc(path, when);
            return path;
        }

        public void Dispose() => Directory.Delete(_root, true);
    }
}
