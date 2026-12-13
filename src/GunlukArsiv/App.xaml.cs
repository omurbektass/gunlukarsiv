using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using GunlukArsiv.Helpers;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;
using GunlukArsiv.Views;

namespace GunlukArsiv;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private MainViewModel? _viewModel;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Tek örnek: aynı günlük dosyasının iki pencereden düzenlenip birbirinin üzerine yazmasını önler.
        _singleInstance = new Mutex(initiallyOwned: true, @"Local\GunlukArsiv.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            ActivateExistingInstance();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AsyncRelayCommand.UnhandledError = ReportUnexpected;

        // GUNLUKARSIV_SETTINGS: geliştirme ve testlerde gerçek ayarlara dokunmamak için farklı bir ayar dosyası kullanılabilir.
        var settingsPath = Environment.GetEnvironmentVariable("GUNLUKARSIV_SETTINGS");
        var settingsService = new SettingsService(string.IsNullOrWhiteSpace(settingsPath) ? SettingsService.DefaultSettingsPath : settingsPath);
        var settings = settingsService.Load();
        Loc.Apply(settings.Language);
        ThemeService.Apply(settings.Theme);

        _viewModel = new MainViewModel(settingsService, settings);
        var window = new MainWindow(_viewModel, settings);
        MainWindow = window;
        window.Show();

        if (!await _viewModel.InitializeAsync())
        {
            Shutdown();
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _viewModel?.SaveOnSessionEnding();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ThemeService.StopListening();
        if (_singleInstance is not null)
        {
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Beklenmeyen hatada önce yazıyı korumaya çalış, ardından kullanıcıyı bilgilendir.
        try
        {
            _viewModel?.SaveOnSessionEnding();
        }
        catch (Exception)
        {
        }

        ReportUnexpected(e.Exception);
        e.Handled = true;
    }

    private static void ReportUnexpected(Exception ex)
    {
        Debug.WriteLine(ex);
        Dialogs.Error(Loc.F("Error_Unexpected", ex.Message));
    }

    private static void ActivateExistingInstance()
    {
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            using (process)
            {
                if (process.Id != current.Id && process.MainWindowHandle != IntPtr.Zero)
                {
                    NativeMethods.BringToFront(process.MainWindowHandle);
                    return;
                }
            }
        }
    }
}
