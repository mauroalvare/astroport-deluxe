namespace Astroport;

/// <summary>Which system this is. The pages ask here, so that the Linux ones can be looked at from Windows while they are made.</summary>
internal static class Here
{
    public static bool Linux { get; } = !OperatingSystem.IsWindows()
#if DEBUGSHOTS
        || Environment.GetEnvironmentVariable("ASTROPORT_LINUX") == "1"
#endif
        ;
}
