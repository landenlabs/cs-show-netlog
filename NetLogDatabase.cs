// Copyright (c) 2026 LanDen Labs - Dennis Lang
using Microsoft.Data.Sqlite;

namespace ShowNetLog;

/// <summary>Read-only access to the NetLimiter statistics database.</summary>
public static class NetLogDatabase
{
    /// <summary>Maximum number of (most recent) rows returned by <see cref="ReadRecent"/>.</summary>
    public const int MaxRows = 1000;

    private const int ProgressInterval = 50;

    private const string RecentConnectionsSql = """
        SELECT
            strftime('%Y-%m-%d %H:%M:%S', printf('%d', (c.TimeStart/1000 - 11644473600)), 'unixepoch', 'localtime') AS [StartTime],
            c.TimeDuration AS [Duration],
            a.Path AS [AppPath],
            c.Proto AS [Protocol],
            CASE
                WHEN v4_local.Ip IS NOT NULL THEN
                    ((v4_local.Ip & 255) || '.' || ((v4_local.Ip >> 8) & 255) || '.' || ((v4_local.Ip >> 16) & 255) || '.' || ((v4_local.Ip >> 24) & 255))
                WHEN v6_local.Id IS NOT NULL THEN
                    printf('%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x',
                        (v6_local.Ip1 & 255), ((v6_local.Ip1 >> 8) & 255), ((v6_local.Ip1 >> 16) & 255), ((v6_local.Ip1 >> 24) & 255),
                        (v6_local.Ip2 & 255), ((v6_local.Ip2 >> 8) & 255), ((v6_local.Ip2 >> 16) & 255), ((v6_local.Ip2 >> 24) & 255),
                        (v6_local.Ip3 & 255), ((v6_local.Ip3 >> 8) & 255), ((v6_local.Ip3 >> 16) & 255), ((v6_local.Ip3 >> 24) & 255),
                        (v6_local.Ip4 & 255), ((v6_local.Ip4 >> 8) & 255), ((v6_local.Ip4 >> 16) & 255), ((v6_local.Ip4 >> 24) & 255)
                    )
                ELSE 'Unknown'
            END AS [LocalIp],
            c.LocalPort AS [LocalPort],
            CASE
                WHEN v4_remote.Ip IS NOT NULL THEN
                    ((v4_remote.Ip & 255) || '.' || ((v4_remote.Ip >> 8) & 255) || '.' || ((v4_remote.Ip >> 16) & 255) || '.' || ((v4_remote.Ip >> 24) & 255))
                WHEN v6_remote.Id IS NOT NULL THEN
                    printf('%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x:%02x%02x',
                        (v6_remote.Ip1 & 255), ((v6_remote.Ip1 >> 8) & 255), ((v6_remote.Ip1 >> 16) & 255), ((v6_remote.Ip1 >> 24) & 255),
                        (v6_remote.Ip2 & 255), ((v6_remote.Ip2 >> 8) & 255), ((v6_remote.Ip2 >> 16) & 255), ((v6_remote.Ip2 >> 24) & 255),
                        (v6_remote.Ip3 & 255), ((v6_remote.Ip3 >> 8) & 255), ((v6_remote.Ip3 >> 16) & 255), ((v6_remote.Ip3 >> 24) & 255),
                        (v6_remote.Ip4 & 255), ((v6_remote.Ip4 >> 8) & 255), ((v6_remote.Ip4 >> 16) & 255), ((v6_remote.Ip4 >> 24) & 255)
                    )
                ELSE 'Unknown'
            END AS [RemoteIp],
            c.RemotePort AS [RemotePort],
            COALESCE(v4_local.DomName, v6_local.DomName, 'Unknown / No Domain') AS [LocalDomain],
            COALESCE(v4_remote.DomName, v6_remote.DomName, 'Unknown / No Domain') AS [RemoteDomain],
            c.TotalDataIn AS [DataIn],
            c.TotalDataOut AS [DataOut]
        FROM Cnns c
        LEFT JOIN Apps a ON c.AppId = a.Id
        LEFT JOIN IpsV4 v4_local ON c.LocalIpId = v4_local.Ip
        LEFT JOIN IpsV6 v6_local ON c.LocalIpId = v6_local.Id
        LEFT JOIN IpsV4 v4_remote ON c.RemoteIpId = v4_remote.Ip
        LEFT JOIN IpsV6 v6_remote ON c.RemoteIpId = v6_remote.Id
        WHERE c.TotalDataIn > 0 OR c.TotalDataOut > 0
        ORDER BY c.TimeStart DESC
        LIMIT $maxRows;
        """;

    /// <summary>
    /// Reads the most recent connections that transferred data, newest first.
    /// </summary>
    /// <remarks>
    /// Blocking by design: SQLite has no asynchronous I/O and the Microsoft.Data.Sqlite
    /// *Async methods run synchronously, so call this from a background thread.
    /// </remarks>
    public static List<NetLogEntry> ReadRecent(
        string dbPath, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly,
            // A pooled connection keeps NetLimiter's live database file open after Dispose.
            Pooling = false,
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = RecentConnectionsSql;
        command.Parameters.AddWithValue("$maxRows", MaxRows);

        using var reader = command.ExecuteReader();
        List<NetLogEntry> entries = new(MaxRows);
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            entries.Add(new NetLogEntry
            {
                StartTime = reader.GetDateTime(0),
                Duration = reader.GetInt64(1),
                AppPath = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Protocol = reader.IsDBNull(3) ? "" : reader.GetString(3),
                LocalIp = reader.GetString(4),
                LocalPort = reader.GetInt32(5),
                RemoteIp = reader.GetString(6),
                RemotePort = reader.GetInt32(7),
                LocalDomain = reader.GetString(8),
                RemoteDomain = reader.GetString(9),
                DataIn = reader.GetInt64(10),
                DataOut = reader.GetInt64(11),
            });

            if (entries.Count % ProgressInterval == 0) progress?.Report(entries.Count);
        }

        return entries;
    }
}
