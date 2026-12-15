using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using WinNutCPlus.App.Localization;
using WinNutCPlus.App.Services;
using WinNutCPlus.App.ViewModels;
using WinNutCPlus.App.Views;
using WinNutCPlus.Core.Update;

namespace WinNutCPlus.App;

public partial class App : Application
{
    private AppHost? _host;
    private TrayIcon? _trayIcon;
    private ShutdownWindow? _shutdownWindow;
    private MainWindow? _mainWindow;
    private TrayFlyoutWindow? _flyout;

    /// <summary>Called from a background pipe listener when another launch attempt requests activation.</summary>
    public static void RequestForegroundActivation()
    {
        if (Current is not App app || app._mainWindow is null) return;

        Dispatcher.UIThread.Post(() => app.RestoreMainWindow(app._mainWindow));
    }

    /// <summary>
    /// Shows the main window, (re-)establishing it as the desktop lifetime's MainWindow. Needed because a window started minimized to
    /// tray (see OnFrameworkInitializationCompleted) is never assigned as MainWindow or shown in
    /// the first place, so both must be set up here the first time it's actually requested.
    /// </summary>
    private void RestoreMainWindow(MainWindow mainWindow)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow ??= mainWindow;
        }

        mainWindow.Show();
        mainWindow.WindowState = WindowState.Normal;
        mainWindow.Activate();
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? Array.Empty<string>();
            _host = new AppHost(args);

            ThemeService.Apply(_host.Settings.LG_Theme);

            // The app quits only when asked to (tray menu, or closing the main window without
            // close-to-tray). The hidden tray flyout would otherwise keep it alive.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppDomain.CurrentDomain.UnhandledException += (_, e) => HandleCrash(e.ExceptionObject as Exception);

            var mainViewModel = new MainWindowViewModel(_host);
            var mainWindow = new MainWindow { DataContext = mainViewModel };
            _mainWindow = mainWindow;

            SetupTrayIcon(mainWindow, mainViewModel);
            SetupShutdownCoordinator(mainViewModel);
            SetupUpdateChecker(mainViewModel);

            if (_host.Settings.MinimizeOnStart && _host.Settings.MinimizeToTray)
            {
                // Skip ever assigning/showing the window instead of showing then hiding it: the
                // classic desktop lifetime always calls Show() on whatever's assigned to
                // MainWindow, and hiding it back afterward still flashes it visible for a frame.
                // RestoreMainWindow() assigns it once the user actually asks for it.
                _trayIcon!.IsVisible = true;
            }
            else
            {
                desktop.MainWindow = mainWindow;
            }

            desktop.ShutdownRequested += async (_, _) =>
            {
                if (mainViewModel.IsConnected)
                {
                    await mainViewModel.DisconnectCommand.ExecuteAsync(null);
                }

                _host.Dispose();
            };

            if (_host.ImportedLegacySettings is { } imported)
            {
                ToastService.Send("WinNutCPlus", Localize.Format("ToastImportedSettings", imported.FieldsImported));
            }

            if (_host.Settings.NUT_AutoReconnect)
            {
                Dispatcher.UIThread.Post(async () => await mainViewModel.ConnectCommand.ExecuteAsync(null));
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void HandleCrash(Exception? exception)
    {
        if (_host is null || exception is null) return;

        _host.LogFile.LogTracing("Unhandled exception encountered.", Core.Models.LogLevel.Error, this);
        _host.LogFile.LogException(exception, this);

        var report = WinNutCPlus.Core.Logging.CrashReporter.BuildReport(
            exception, _host.LogFile.LastEvents, _host.Settings, "0.1.0-dev");

        var window = new CrashWindow(report, _host.DataDirectory);
        window.Show();
    }

    private FAContentDialog? _updateDialog;

    private void SetupUpdateChecker(MainWindowViewModel mainViewModel)
    {
        mainViewModel.CheckForUpdatesRequested += async () => await CheckForUpdatesAsync(manual: true);

        if (_host!.Settings.UP_CheckAtStart &&
            UpdateChecker.UpdateCheckDelayPassed(_host.Settings.UP_AutoChkDelay, _host.Settings.UP_LastCheck))
        {
            Dispatcher.UIThread.Post(async () => await CheckForUpdatesAsync(manual: false));
        }
    }

    /// <summary>Shows an update dialog in the main window, opening the window first if it is in the tray.</summary>
    private async void ShowUpdateDialog(FAContentDialog dialog)
    {
        _updateDialog = dialog;
        RestoreMainWindow(_mainWindow!);
        await dialog.ShowAsync(_mainWindow);
        if (_updateDialog == dialog) _updateDialog = null;
    }

    /// <summary>
    /// A manual check reports progress and its outcome in a dialog. Toasts aren't enough there:
    /// Windows can suppress them, which makes the button look dead. The startup check stays silent
    /// unless there is an update to offer.
    /// </summary>
    private async Task CheckForUpdatesAsync(bool manual)
    {
        FAContentDialog? status = null;
        if (manual)
        {
            // Already checking or showing a result: just bring it into view.
            if (_updateDialog is not null)
            {
                RestoreMainWindow(_mainWindow!);
                return;
            }

            status = UpdateDialogs.Checking();
            ShowUpdateDialog(status);
        }

        void Report(string message, string detail)
        {
            if (status is not null) UpdateDialogs.ShowResult(status, message, detail);
        }

        var checker = _host!.UpdateChecker;
        var result = await checker.CheckForUpdatesAsync(_host.Settings.UP_Branch == 1);

        _host.Settings.UP_LastCheck = DateTime.Now;
        _host.SettingsStore.Save();

        if (result.Error is not null)
        {
            _host.LogFile.LogTracing("Update check failed.", Core.Models.LogLevel.Notice, this);
            Report(Localize.Get("UpdateCheckFailed"), result.Error.Message);
            return;
        }

        if (result.LatestRelease is null || !IsNewerVersion(result.LatestRelease.TagName))
        {
            _host.LogFile.LogTracing("No newer version available.", Core.Models.LogLevel.Notice, this);
            Report(Localize.Get("UpdateNoneAvailable"), $"WinNutCPlus {CurrentVersion.ToString(3)}");
            return;
        }

        if (result.LatestReleaseAsset is null)
        {
            _host.LogFile.LogTracing("Latest release has no installer asset.", Core.Models.LogLevel.Error, this);
            Report(Localize.Get("UpdateCheckFailed"), result.LatestRelease.HtmlUrl);
            return;
        }

        // Only one content dialog can be open in a window.
        status?.Hide();
        var vm = new UpdateAvailableViewModel(checker, result.LatestRelease, result.LatestReleaseAsset);
        ShowUpdateDialog(UpdateDialogs.Available(vm));
    }

    private static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1, 0);

    private static bool IsNewerVersion(string tagName)
    {
        try
        {
            var latest = new Version(tagName.TrimStart('v', 'V'));
            return latest > CurrentVersion;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private void SetupShutdownCoordinator(MainWindowViewModel mainViewModel)
    {
        var coordinator = _host!.ShutdownCoordinator;

        coordinator.ShutdownRequested += async () =>
        {
            if (_host.Settings.PW_Immediate)
            {
                await coordinator.ExecuteShutdownActionAsync().ConfigureAwait(false);
                return;
            }

            var vm = new ShutdownViewModel(_host, coordinator);
            _shutdownWindow = new ShutdownWindow(vm);
            vm.Start(mainViewModel.BatteryCharge, mainViewModel.BatteryRuntimeText);
            _shutdownWindow.Show();
        };

        coordinator.ShutdownCanceled += () =>
        {
            if (_shutdownWindow is null) return;
            _shutdownWindow.AllowClose();
            _shutdownWindow.Close();
            _shutdownWindow = null;
        };
    }

    /// <summary>
    /// Builds a live tray tooltip reflecting current connection/battery state (e.g.
    /// "WinNutCPlus — On battery (45%) — 00:12:30"), matching the original app's dynamic
    /// NotifyIcon.Text. Truncated to 63 chars — the classic Windows tray tooltip limit the
    /// original app defensively respected (Event_UpdateNotifyIconStr in WinNUT.vb).
    /// </summary>
    private void UpdateTrayTooltip(MainWindowViewModel viewModel)
    {
        if (_trayIcon is null) return;

        var text = $"WinNutCPlus — {viewModel.StatusText}";

        if (viewModel.IsConnected)
        {
            text += $" ({viewModel.BatteryCharge:0}%)";
            if (viewModel.BatteryRuntimeText != "-" && viewModel.BatteryRuntimeText != Localize.Get("RuntimeUnavailable"))
            {
                text += $" — {viewModel.BatteryRuntimeText}";
            }
        }

        if (text.Length > 63)
        {
            text = text[..60] + "...";
        }

        _trayIcon.ToolTipText = text;
    }

    private void OpenPage(MainWindow mainWindow, string page)
    {
        RestoreMainWindow(mainWindow);
        mainWindow.Navigate(page);
    }

    private void SetupTrayIcon(MainWindow mainWindow, MainWindowViewModel viewModel)
    {
        _trayIcon = new TrayIcon
        {
            Icon = IconProvider.BaseAppIcon,
            ToolTipText = "WinNutCPlus",
            IsVisible = false,
        };

        // Window.Icon (taskbar) is hidden by FAAppWindow.Icon, which is only its title bar image.
        ((Window)mainWindow).Icon = IconProvider.BaseAppIcon;

        // Required since Avalonia 12.2: a TrayIcon that isn't registered with the application
        // is never added to the notification area.
        TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });

        var showItem = new NativeMenuItem(Localize.Get("MainShowWindow"));
        showItem.Click += (_, _) => RestoreMainWindow(mainWindow);

        var connectItem = new NativeMenuItem(Localize.Get("MenuConnect"));
        connectItem.Click += async (_, _) => await viewModel.ConnectCommand.ExecuteAsync(null);

        var disconnectItem = new NativeMenuItem(Localize.Get("MenuDisconnect"));
        disconnectItem.Click += async (_, _) => await viewModel.DisconnectCommand.ExecuteAsync(null);

        void SyncTrayState()
        {
            var icon = IconProvider.GetIcon(viewModel.IconIndex);
            _trayIcon!.Icon = icon;
            ((Window)mainWindow).Icon = icon;
            UpdateTrayTooltip(viewModel);
            connectItem.IsVisible = !viewModel.IsConnected;
            disconnectItem.IsVisible = viewModel.IsConnected;
        }

        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainWindowViewModel.IconIndex)
                or nameof(MainWindowViewModel.StatusText)
                or nameof(MainWindowViewModel.BatteryCharge)
                or nameof(MainWindowViewModel.BatteryRuntimeText)
                or nameof(MainWindowViewModel.IsConnected))
            {
                SyncTrayState();
            }
        };
        SyncTrayState();

        var settingsItem = new NativeMenuItem(Localize.Get("MenuSettings"));
        settingsItem.Click += (_, _) => OpenPage(mainWindow, "connection");

        var updateItem = new NativeMenuItem(Localize.Get("MenuCheckUpdates"));
        updateItem.Click += (_, _) => viewModel.CheckForUpdatesCommand.Execute(null);

        var exitItem = new NativeMenuItem(Localize.Get("MenuExit"));
        exitItem.Click += (_, _) =>
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown();
            }
        };

        _trayIcon.Menu = new NativeMenu
        {
            Items =
            {
                showItem,
                new NativeMenuItemSeparator(),
                connectItem,
                disconnectItem,
                new NativeMenuItemSeparator(),
                settingsItem,
                updateItem,
                new NativeMenuItemSeparator(),
                exitItem,
            },
        };

        _trayIcon.Clicked += (_, _) =>
        {
            if (_flyout is null)
            {
                _flyout = new TrayFlyoutWindow { DataContext = viewModel };
                _flyout.OpenRequested += () => RestoreMainWindow(mainWindow);
                _flyout.SettingsRequested += () => OpenPage(mainWindow, "connection");
            }

            _flyout.Toggle();
        };

        mainWindow.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty && mainWindow.WindowState == WindowState.Minimized
                && _host!.Settings.MinimizeToTray)
            {
                mainWindow.Hide();
                _trayIcon!.IsVisible = true;
            }
        };

        mainWindow.Closing += (_, e) =>
        {
            // Never hold up Windows shutting down (which this app may itself have requested).
            if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;

            if (_host!.Settings.CloseToTray && _host.Settings.MinimizeToTray)
            {
                e.Cancel = true;
                mainWindow.Hide();
                _trayIcon!.IsVisible = true;
            }
            else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                Dispatcher.UIThread.Post(() => desktop.Shutdown());
            }
        };
    }
}
