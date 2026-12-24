// Copyright (c) 2026 LanDen Labs - Dennis Lang
namespace ShowNetLog;

/// <summary>One immutable connection row from the NetLimiter database.</summary>
/// <remarks>
/// Deliberately a class, not a record: WPF selection compares items with Equals,
/// so value equality would confuse rows that happen to hold identical data.
/// </remarks>
public sealed class NetLogEntry
{
    public required DateTime StartTime { get; init; }

    /// <summary>Connection duration in milliseconds.</summary>
    public required long Duration { get; init; }

    public required string AppPath { get; init; }
    public required string Protocol { get; init; }
    public required string LocalIp { get; init; }
    public required int LocalPort { get; init; }
    public required string RemoteIp { get; init; }
    public required int RemotePort { get; init; }
    public required string LocalDomain { get; init; }
    public required string RemoteDomain { get; init; }
    public required long DataIn { get; init; }
    public required long DataOut { get; init; }
}
