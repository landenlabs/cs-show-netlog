// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace ShowNetLog;

public partial class MainWindow : Window
{
    private const double ZoomStep = 0.1;
    private const double MinZoom = 0.5;
    private const double MaxZoom = 3.0;
    private const double BaseFontSize = 12;

    private readonly string _dbPath = @"C:\ProgramData\Locktime\NetLimiter\5\Stats\nlstats.db";
    private readonly List<NetLogEntry> _logs = [];
    private readonly ObservableCollection<PortFilterItem> _portFilters = [];
    private readonly ListCollectionView _logsView;
    private readonly CancellationTokenSource _closing = new();
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(30) };

    // Filter state captured once per refresh so FilterLogs does not query controls for every row.
    private string _filterText = "";
    private bool _showUnknownRemotes;
    private HashSet<int> _hiddenPorts = [];

    private bool _isLoading;
    private double _currentZoom = 1.0;
    private SummaryWindow? _summaryWindow;

    public MainWindow()
    {
        InitializeComponent();

        _logsView = new ListCollectionView(_logs) { Filter = FilterLogs };
        LogDataGrid.ItemsSource = _logsView;
        PortFilterComboBox.ItemsSource = _portFilters;

        _statusTimer.Tick += (_, _) => UpdateNetLimiterStatus();
        _statusTimer.Start();

        Loaded += async (_, _) => await LoadDataAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _statusTimer.Stop();
        _closing.Cancel();
        _closing.Dispose();
        base.OnClosed(e);
    }

    private bool FilterLogs(object obj) =>
        obj is NetLogEntry entry
        && (_showUnknownRemotes || entry.RemoteIp != "Unknown")
        && !_hiddenPorts.Contains(entry.RemotePort)
        && (string.IsNullOrWhiteSpace(_filterText)
            || Matches(entry.AppPath)
            || Matches(entry.LocalIp)
            || Matches(entry.RemoteIp)
            || Matches(entry.LocalDomain)
            || Matches(entry.RemoteDomain));

    private bool Matches(string value) => value.Contains(_filterText, StringComparison.OrdinalIgnoreCase);

    private void RefreshView()
    {
        _filterText = FilterTextBox.Text;
        _showUnknownRemotes = RemoteAllCheckBox.IsChecked == true;
        _hiddenPorts = [.. _portFilters.Where(p => !p.IsSelected).Select(p => p.Port)];
        _logsView.Refresh();
    }

    private async Task LoadDataAsync()
    {
        // Runs only on the UI thread, so a plain flag is enough to reject overlapping loads.
        if (_isLoading) return;
        _isLoading = true;

        UpdateNetLimiterStatus();
        RefreshButton.IsEnabled = false;
        StatusTextBlock.Text = "Loading data...";
        LoadingProgressBar.Maximum = NetLogDatabase.MaxRows;
        LoadingProgressBar.Value = 0;
        LoadingProgressBar.IsIndeterminate = true;
        LoadingProgressBar.Visibility = Visibility.Visible;

        var cancellationToken = _closing.Token;
        try
        {
            if (!File.Exists(_dbPath))
            {
                StatusTextBlock.Text = "Database not found.";
                ShowError($"Database file not found: {_dbPath}");
                return;
            }

            // Progress<T> marshals its callback back to this (UI) thread.
            var progress = new Progress<int>(ShowProgress);
            var entries = await Task.Run(
                () => NetLogDatabase.ReadRecent(_dbPath, progress, cancellationToken), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            ShowEntries(entries);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Window closed while loading; nothing left to update.
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = "Error loading data.";
            ShowError($"Error loading data: {ex.Message}");
        }
        finally
        {
            LoadingProgressBar.IsIndeterminate = false; // stops the animation clock
            LoadingProgressBar.Visibility = Visibility.Collapsed;
            RefreshButton.IsEnabled = true;
            _isLoading = false;
        }
    }

    private void ShowProgress(int loadedCount)
    {
        LoadingProgressBar.IsIndeterminate = false;
        LoadingProgressBar.Value = loadedCount;
        StatusTextBlock.Text = $"Loading {loadedCount} of up to {NetLogDatabase.MaxRows}...";
    }

    private void ShowEntries(List<NetLogEntry> entries)
    {
        _logs.Clear();
        _logs.AddRange(entries);

        _portFilters.Clear();
        foreach (var port in entries.Select(e => e.RemotePort).Distinct().Order())
        {
            var item = new PortFilterItem(port);
            item.PropertyChanged += PortFilter_PropertyChanged;
            _portFilters.Add(item);
        }

        RefreshView();
        UpdateStatusAndRange();
        _summaryWindow?.UpdateData(_logs);
    }

    private void UpdateStatusAndRange()
    {
        StatusTextBlock.Text = $"Loaded {_logs.Count} entries.";

        if (_logs.Count == 0)
        {
            TimeRangeTextBlock.Text = "No data loaded.";
            return;
        }

        var min = _logs.Min(l => l.StartTime);
        var max = _logs.Max(l => l.StartTime);
        TimeRangeTextBlock.Text = $"From:  {Format(min)}  To:  {Format(max)}";

        static string Format(DateTime time) =>
            $"{time.ToString("ddd d-MMM-yyyy h:mm tt", CultureInfo.InvariantCulture)} {TimeZoneAbbreviation(time)}";
    }

    /// <summary>Capital letters of the zone name, e.g. "Eastern Daylight Time" gives "EDT".</summary>
    private static string TimeZoneAbbreviation(DateTime time)
    {
        var zone = TimeZoneInfo.Local;
        var name = zone.IsDaylightSavingTime(time) ? zone.DaylightName : zone.StandardName;
        var abbreviation = string.Concat(name.Where(char.IsUpper));
        return abbreviation.Length > 0 ? abbreviation : name;
    }

    /// <summary>Shows the NetLimiter button label in red when the log has stopped being written.</summary>
    private void UpdateNetLimiterStatus()
    {
        var lastLog = NetLimiterApp.GetLastLogTimeUtc(_dbPath);
        var isRunning = DateTime.UtcNow - lastLog <= NetLimiterApp.StaleAfter; // false when there is no log

        if (isRunning)
        {
            NetLimiterButton.ClearValue(ForegroundProperty);
            NetLimiterButton.ClearValue(FontWeightProperty);
        }
        else
        {
            NetLimiterButton.Foreground = Brushes.Red;
            NetLimiterButton.FontWeight = FontWeights.Bold;
        }

        var state = isRunning ? "NetLimiter is logging." : "NetLimiter does not appear to be running.";
        var lastWrite = lastLog is { } time ? $"{time.ToLocalTime():yyyy-MM-dd HH:mm:ss}" : "never";
        NetLimiterButton.ToolTip = $"{state}\nLast log update: {lastWrite}\nClick to open NetLimiter.";
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);

    private void PortFilter_PropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshView();

    private void FilterTextBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshView();

    private void RemoteAllCheckBox_Changed(object sender, RoutedEventArgs e) => RefreshView();

    private void NetLimiterButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            NetLimiterApp.Open();
        }
        catch (Exception ex)
        {
            ShowError($"Unable to open NetLimiter: {ex.Message}");
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await LoadDataAsync();

    private void SummaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_summaryWindow is not null)
        {
            _summaryWindow.Activate();
            return;
        }

        _summaryWindow = new SummaryWindow(_logs) { Owner = this };
        _summaryWindow.Closed += (_, _) => _summaryWindow = null;
        _summaryWindow.Show();
    }

    private void GroupByAppCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        _logsView.GroupDescriptions.Clear();
        if (GroupByAppCheckBox.IsChecked == true)
        {
            _logsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(NetLogEntry.AppPath)));
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = new SettingsWindow(LocalIpColumn.Visibility == Visibility.Visible) { Owner = this };
        settings.AllColumnsChanged += (_, showAll) =>
        {
            var visibility = showAll ? Visibility.Visible : Visibility.Collapsed;
            LocalIpColumn.Visibility = visibility;
            LocalDomainColumn.Visibility = visibility;
        };
        settings.ShowDialog();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => UpdateZoom(ZoomStep);

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => UpdateZoom(-ZoomStep);

    private void UpdateZoom(double delta)
    {
        _currentZoom = Math.Clamp(_currentZoom + delta, MinZoom, MaxZoom);
        ZoomTextBlock.Text = $"{Math.Round(_currentZoom * 100)}%";
        LogDataGrid.FontSize = BaseFontSize * _currentZoom;
    }
}
