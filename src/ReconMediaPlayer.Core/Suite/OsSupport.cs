using System.Runtime.Versioning;
using Microsoft.Win32;

namespace ReconMediaPlayer.Core.Suite;

/// <summary>
/// The Windows the app supports: Windows 10 22H2 or later, 64-bit, and not a server. The Windows
/// installer refuses older builds itself (scripts/pack.ps1); this covers the portable copy and
/// server editions. A Mac refuses below macOS 14 by itself (build/mac-info.plist).
/// </summary>
public static class OsSupport
{
    public const int OldestWindowsBuild = 19045;

    /// <summary>Set to 1 to run anyway. For the release checks, which run on Windows Server.</summary>
    public const string Override = "RMP_ALLOW_UNSUPPORTED_OS";

    public const string Server = "RT Media Player doesn't support Windows Server.";

    public const string TooOld = "RT Media Player needs Windows 10 version 22H2 or later.";

    /// <summary>Why this Windows isn't supported, in English for the word list, or null when it is.</summary>
    public static string? Problem(int build, bool server) =>
        server ? Server : build < OldestWindowsBuild ? TooOld : null;

    public static string? ThisComputer() =>
        OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable(Override) != "1"
            ? Problem(Environment.OSVersion.Version.Build, IsServer())
            : null;

    [SupportedOSPlatform("windows")]
    private static bool IsServer() =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallationType", null)
            is string kind && kind.StartsWith("Server", StringComparison.OrdinalIgnoreCase);
}
