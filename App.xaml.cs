// Copyright (c) 2026 LanDen Labs - Dennis Lang
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace ShowNetLog;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Handle exceptions on non-UI threads
        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
            LogException(ev.ExceptionObject as Exception, "AppDomain.UnhandledException");

        // Handle exceptions in async Tasks
        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            LogException(ev.Exception, "TaskScheduler.UnobservedTaskException");
            ev.SetObserved();
        };

        base.OnStartup(e);
    }

    // e.Handled is left false so the app still exits as it normally would, after logging the details.
    private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e) =>
        LogException(e.Exception, "DispatcherUnhandledException");

    private static void LogException(Exception? ex, string source)
    {
        if (ex is null) return;

        // Exception.ToString() includes the type, message, stack trace and all inner exceptions.
        var message = $"""

            [CRASH] {source} caught an unhandled exception:
            Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}
            {ex}
            """;

        // In a WinExe, Console.Error might not be visible unless launched from a terminal,
        // so also trace, which shows in the Output window of VS.
        Console.Error.WriteLine(message);
        Trace.WriteLine(message);
    }
}
