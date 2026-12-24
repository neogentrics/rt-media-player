using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace ReconMediaPlayer.Core.Suite.Link;

/// <summary>
/// The system's encrypted storage, holding the one key that locks the saved links. Null from
/// <see cref="Key"/> means this computer has no safe place just now: links then last until the
/// app closes, and nothing saved before is overwritten.
/// </summary>
public interface IKeySafe
{
    byte[]? Key();
}

public static class KeySafe
{
    private const string Service = "RT Media Player App Link";
    private const string Account = "rt-media-player";

    public static IKeySafe ForThisComputer(string dataFolder) =>
        OperatingSystem.IsWindows() ? new WindowsSafe(Path.Combine(dataFolder, "link-key.dat"))
        : OperatingSystem.IsMacOS() ? new Keychain()
        : new SecretService();

    /// <summary>The Windows Data Protection API: the file only opens for this person on this computer.</summary>
    [SupportedOSPlatform("windows")]
    private sealed class WindowsSafe(string file) : IKeySafe
    {
        public byte[]? Key()
        {
            try
            {
                if (File.Exists(file)) return Protect(File.ReadAllBytes(file), unlock: true);
                var key = RandomNumberGenerator.GetBytes(32);
                var locked = Protect(key, unlock: false);
                if (locked is null) return null;
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllBytes(file, locked);
                return key;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Blob
        {
            public int Length;
            public IntPtr Data;
        }

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);

        [DllImport("crypt32.dll", SetLastError = true)]
        private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        private static byte[]? Protect(byte[] bytes, bool unlock)
        {
            const int noWindows = 0x1;
            var held = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var input = new Blob { Length = bytes.Length, Data = held.AddrOfPinnedObject() };
                var done = unlock
                    ? CryptUnprotectData(ref input, 0, 0, 0, 0, noWindows, out var output)
                    : CryptProtectData(ref input, Service, 0, 0, 0, noWindows, out output);
                if (!done) return null;
                var result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, output.Length);
                LocalFree(output.Data);
                return result;
            }
            finally
            {
                held.Free();
            }
        }
    }

    // The key is given to these tools on their input, never on the command line, where any
    // program could read it.
    private sealed class Keychain : IKeySafe
    {
        public byte[]? Key()
        {
            const int notFound = 44;
            string[] find = ["find-generic-password", "-s", Service, "-a", Account, "-w"];
            var (code, found) = Run("/usr/bin/security", null, find);
            if (code == 0) return FromHex(found);
            if (code != notFound) return null;
            var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            Run("/usr/bin/security", $"add-generic-password -s \"{Service}\" -a \"{Account}\" -w {made}\n", "-i");
            var (again, saved) = Run("/usr/bin/security", null, find);
            return again == 0 ? FromHex(saved) : null;
        }
    }

    private sealed class SecretService : IKeySafe
    {
        public byte[]? Key()
        {
            string[] find = ["lookup", "application", Account, "use", "app-link"];
            var (code, found) = Run("secret-tool", null, find);
            if (code == 0 && FromHex(found) is { } key) return key;
            // 1 with nothing said is "not there yet"; anything else is no safe to write to.
            if (code != 1 || found.Trim().Length > 0) return null;
            var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            Run("secret-tool", made, "store", "--label=" + Service, "application", Account, "use", "app-link");
            var (again, saved) = Run("secret-tool", null, find);
            return again == 0 ? FromHex(saved) : null;
        }
    }

    private static byte[]? FromHex(string text)
    {
        var hex = text.Trim();
        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? Convert.FromHexString(hex) : null;
    }

    private static (int Code, string Output) Run(string program, string? input, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(program)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (input is not null) process.StandardInput.Write(input);
            process.StandardInput.Close();
            // Long enough for someone to answer the system asking them to unlock it.
            if (!process.WaitForExit(TimeSpan.FromSeconds(60)))
            {
                process.Kill();
                return (-1, "");
            }
            return (process.ExitCode, output.GetAwaiter().GetResult());
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            return (-1, "");
        }
    }
}
