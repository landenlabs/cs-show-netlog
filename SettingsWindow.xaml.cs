// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.IO;
using System.Windows;

namespace ShowNetLog;

public partial class SettingsWindow : Window
{
    public event EventHandler<bool>? AllColumnsChanged;

    public SettingsWindow(bool currentShowAll)
    {
        InitializeComponent();
        AllColumnsCheckBox.IsChecked = currentShowAll;

        VersionText.Text = $"Version: {typeof(SettingsWindow).Assembly.GetName().Version}";

        // The executable's timestamp stands in for the build date. Assembly.Location is not
        // usable here: it is empty in the single-file build made by publish.bat.
        BuildDateText.Text = Environment.ProcessPath is { } exePath
            ? $"Build Date: {File.GetLastWriteTime(exePath):yyyy-MM-dd HH:mm:ss}"
            : "Build Date: unknown";
    }

    private void AllColumnsCheckBox_Click(object sender, RoutedEventArgs e) =>
        AllColumnsChanged?.Invoke(this, AllColumnsCheckBox.IsChecked == true);

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
