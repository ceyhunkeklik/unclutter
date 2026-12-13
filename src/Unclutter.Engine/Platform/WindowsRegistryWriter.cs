using System.Diagnostics;
using System.Security;
using Microsoft.Win32;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;

namespace Unclutter.Engine.Platform;

/// <summary>
/// Exports registry keys with reg.exe, which writes files Registry Editor can import, and removes keys.
/// </summary>
public sealed class WindowsRegistryWriter : IRegistryWriter
{
    private static readonly TimeSpan ExportTimeout = TimeSpan.FromSeconds(60);

    public bool KeyExists(RegistryLocation key)
    {
        var hive = key.Root == RegistryRoot.LocalMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        var view = key.Bitness == RegistryBitness.Bit32 ? RegistryView.Registry32 : RegistryView.Registry64;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var subKey = baseKey.OpenSubKey(key.Path);
            return subKey is not null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            // It may exist but not be readable; the export and removal report what is wrong.
            return true;
        }
    }

    public void Export(RegistryLocation key, string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("export");
        startInfo.ArgumentList.Add($@"{Hive(key)}\{key.Path}");
        startInfo.ArgumentList.Add(file);
        startInfo.ArgumentList.Add("/y");
        startInfo.ArgumentList.Add(key.Bitness == RegistryBitness.Bit32 ? "/reg:32" : "/reg:64");

        using var process = Process.Start(startInfo) ?? throw new CleanupException(CleanupFailure.BackupFailed, "reg.exe did not start.");
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(ExportTimeout))
        {
            process.Kill();
            throw new CleanupException(CleanupFailure.BackupFailed, "reg.exe did not finish.");
        }

        if (process.ExitCode != 0 || !File.Exists(file))
        {
            throw new CleanupException(CleanupFailure.BackupFailed, $"reg.exe failed: {error.Result.Trim()}");
        }

        if (key.Root == RegistryRoot.LocalMachine && key.Bitness == RegistryBitness.Bit32)
        {
            PointAt32BitView(file);
        }
    }

    /// <summary>
    /// reg.exe writes 32-bit keys with their view-relative path (HKEY_LOCAL_MACHINE\SOFTWARE\Tool). Importing
    /// such a file by double-clicking it would restore the key into the 64-bit view, so the paths are
    /// rewritten to HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Tool.
    /// </summary>
    internal static void PointAt32BitView(string file)
    {
        const string software = @"[HKEY_LOCAL_MACHINE\SOFTWARE\";
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(software, StringComparison.OrdinalIgnoreCase) &&
                !lines[i].StartsWith(software + @"WOW6432Node\", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = software + @"WOW6432Node\" + lines[i][software.Length..];
            }
        }

        File.WriteAllLines(file, lines, System.Text.Encoding.Unicode);
    }

    public void DeleteTree(RegistryLocation key)
    {
        var hive = key.Root == RegistryRoot.LocalMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        var view = key.Bitness == RegistryBitness.Bit32 ? RegistryView.Registry32 : RegistryView.Registry64;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            baseKey.DeleteSubKeyTree(key.Path, throwOnMissingSubKey: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            throw new CleanupException(CleanupFailure.AccessDenied, ex.Message, ex);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            throw new CleanupException(CleanupFailure.Other, ex.Message, ex);
        }
    }

    private static string Hive(RegistryLocation key) => key.Root == RegistryRoot.LocalMachine ? "HKLM" : "HKCU";
}
