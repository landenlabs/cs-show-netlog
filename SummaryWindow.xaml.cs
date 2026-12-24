// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.Windows;

namespace ShowNetLog;

public sealed record SummaryItem(string Key, int Count, long TotalDuration);

public partial class SummaryWindow : Window
{
    public SummaryWindow(IReadOnlyCollection<NetLogEntry> data)
    {
        InitializeComponent();
        UpdateData(data);
    }

    public void UpdateData(IReadOnlyCollection<NetLogEntry> data)
    {
        DomainsDataGrid.ItemsSource = Summarize(data, l => l.RemoteDomain);
        PortsDataGrid.ItemsSource = Summarize(data, l => l.RemotePort.ToString());
    }

    private static List<SummaryItem> Summarize(IEnumerable<NetLogEntry> data, Func<NetLogEntry, string> keySelector) =>
    [
        .. data
            .GroupBy(keySelector)
            .Select(g => new SummaryItem(g.Key, g.Count(), g.Sum(l => l.Duration)))
            .OrderByDescending(i => i.Count)
    ];
}
