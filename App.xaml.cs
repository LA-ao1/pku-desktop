using System.IO;
using System.Windows;
using System.Windows.Threading;
using PKUDesktop.Models;
using PKUDesktop.Services;
using PKUDesktop.Views;

namespace PKUDesktop;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\PKUDesktop.SingleInstance";
    private const string ActivateSignalName = @"Local\PKUDesktop.ActivateSignal";

    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWaitHandle;

    protected override void OnStartup(StartupEventArgs e)
    {
        var startupOptions = StartupOptions.Parse(e.Args);

        if (!startupOptions.AllowMultiple)
        {
            _singleInstanceMutex = new Mutex(true, MutexName, out var createdNew);
            if (!createdNew)
            {
                try
                {
                    using var signal = EventWaitHandle.OpenExisting(ActivateSignalName);
                    signal.Set();
                }
                catch
                {
                    // Existing instance may be shutting down already
                }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                Shutdown(0);
                return;
            }

            _ownsSingleInstanceMutex = true;
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateSignalName);
            _activateWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                (_, _) =>
                {
                    try
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            if (MainWindow is MainWindow mainWindow)
                            {
                                mainWindow.RestoreFromTray();
                            }
                        });
                    }
                    catch (InvalidOperationException)
                    {
                        // Dispatcher already shutting down
                    }
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        base.OnStartup(e);
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        SessionEnding += App_SessionEnding;

        var config = AppConfig.Load();
        var credStore = new CredentialStore();
        ThemeService.ApplyTheme(startupOptions.Theme ?? config.Theme);

        var mainWindow = new MainWindow(config, credStore, startupOptions);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void App_SessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        if (MainWindow is MainWindow mainWindow)
        {
            mainWindow.ForceQuitForSessionEnding();
        }
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PKUDesktop");
            Directory.CreateDirectory(dir);
            var logPath = Path.Combine(dir, "crash.log");
            var summary = string.Join(
                Environment.NewLine,
                $"[{DateTimeOffset.Now:O}] Unhandled UI exception",
                $"Type: {e.Exception.GetType().FullName}",
                $"HResult: 0x{e.Exception.HResult:X8}",
                $"StackTrace: {e.Exception.StackTrace}",
                string.Empty);
            File.AppendAllText(logPath, summary);
        }
        catch
        {
            // Never crash again while logging a crash
        }

        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _activateWaitHandle?.Unregister(null);
        }
        catch
        {
            // Ignore shutdown unregister errors
        }
        _activateWaitHandle = null;

        _activateEvent?.Dispose();
        _activateEvent = null;

        if (_singleInstanceMutex is not null)
        {
            if (_ownsSingleInstanceMutex)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore release errors during shutdown
                }
            }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }
}
