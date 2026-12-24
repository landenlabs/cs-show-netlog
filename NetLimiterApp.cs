// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ShowNetLog;

/// <summary>Locates and opens NetLimiter, and reports whether it is still logging.</summary>
public static class NetLimiterApp
{
    /// <summary>NetLimiter is considered stopped when its log is older than this.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(15);

    private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\nlsvc";
    private const string ClientExe = "NLClientApp.exe";

    /// <summary>Path of the NetLimiter client application, or null if it is not installed.</summary>
    public static string? FindClientPath()
    {
        string?[] folders =
        [
            GetServiceFolder(),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Locktime Software", "NetLimiter"),
        ];

        return folders
            .OfType<string>()
            .Select(folder => Path.Combine(folder, ClientExe))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>Opens the NetLimiter client, or the Windows service manager if there is no client.</summary>
    public static void Open()
    {
        // Shell execute is needed for services.msc and for any elevation prompt.
        using var process = Process.Start(new ProcessStartInfo(FindClientPath() ?? "services.msc")
        {
            UseShellExecute = true,
        });
    }

    /// <summary>Time of the last write to the log, or null if it does not exist.</summary>
    /// <remarks>
    /// SQLite appends to the -wal file and only occasionally copies it into the main file,
    /// so the main file alone can look old while NetLimiter is busy logging.
    /// </remarks>
    public static DateTime? GetLastLogTimeUtc(string dbPath)
    {
        string[] files = [dbPath, dbPath + "-wal"];
        return files.Where(File.Exists).Select(f => (DateTime?)File.GetLastWriteTimeUtc(f)).Max();
    }

    private static string? GetServiceFolder()
    {
        using var key = Registry.LocalMachine.OpenSubKey(ServiceKey);
        if (key?.GetValue("ImagePath") is not string imagePath) return null;

        // The path is normally quoted and could be followed by arguments.
        var exePath = imagePath.StartsWith('"') ? imagePath.Split('"')[1] : imagePath;
        return Path.GetDirectoryName(exePath);
    }
}
