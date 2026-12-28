using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace SwiftUIPreviewStudio;

public partial class App : Application
{
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SwiftUI Preview Studio");

    private static readonly string LogPath = Path.Combine(LogDirectory, "startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        base.OnStartup(e);

        try
        {
            var captureMode = e.Args.FirstOrDefault(argument => argument.StartsWith("--previewos-capture=", StringComparison.OrdinalIgnoreCase))?.Split('=', 2)[1];
            var window = new MainWindow(captureMode);
            MainWindow = window;
            window.Show();
            WriteLog("Startup completed successfully.", null);
        }
        catch (Exception ex)
        {
            WriteLog("Main window startup failed.", ex);
            MessageBox.Show(
                $"SwiftUI Preview Studio could not start.\n\n{ex.Message}\n\nA detailed log was saved to:\n{LogPath}",
                "SwiftUI Preview Studio - Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteLog("Unhandled UI exception.", e.Exception);
        MessageBox.Show(
            $"An unexpected error occurred. A log was saved to:\n{LogPath}\n\n{e.Exception.Message}",
            "SwiftUI Preview Studio - Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        WriteLog("Unhandled application-domain exception.", e.ExceptionObject as Exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteLog("Unobserved task exception.", e.Exception);
        e.SetObserved();
    }

    private static void WriteLog(string message, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var content = $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}";
            if (exception is not null)
                content += exception + Environment.NewLine;
            File.AppendAllText(LogPath, content + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // Logging must never prevent application startup or shutdown.
        }
    }
}
