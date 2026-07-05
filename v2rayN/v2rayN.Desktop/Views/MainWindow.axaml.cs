using Avalonia.Controls.Notifications;
using DialogHostAvalonia;
using ServiceLib.Manager;
using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop.Views;

public partial class MainWindow : WindowBase<MainWindowViewModel>
{
    private static Config _config;
    private readonly WindowNotificationManager? _manager;
    private bool _blCloseByUser = false;
    private ProfilesView? _profilesView;

    public MainWindow()
    {
        InitializeComponent();

        _config = AppManager.Instance.Config;
        _manager = new WindowNotificationManager(TopLevel.GetTopLevel(this)) { MaxItems = 3, Position = NotificationPosition.TopRight };

        KeyDown += MainWindow_KeyDown;
        btnToggleConnect.Click += BtnToggleConnect_Click;
        btnTestPingSpeed.Click += BtnTestPingSpeed_Click;
        btnShowLogs.Click += BtnShowLogs_Click;
        btnLoadServers.Click += BtnLoadServers_Click;

        ViewModel = new MainWindowViewModel(UpdateViewHandler);

        _profilesView = new ProfilesView(this);
        tabProfiles2.Content = _profilesView;
        conTheme.Content ??= new ThemeSettingView();

        this.WhenActivated(disposables =>
        {
            AppEvents.SendSnackMsgRequested
                .AsObservable()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(async content => await DelegateSnackMsg(content))
                .DisposeWith(disposables);

            AppEvents.AppExitRequested
                .AsObservable()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => StorageUI())
                .DisposeWith(disposables);

            AppEvents.ShutdownRequested
                .AsObservable()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(Shutdown)
                .DisposeWith(disposables);

            AppEvents.ShowHideWindowRequested
                .AsObservable()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(ShowHideWindow)
                .DisposeWith(disposables);
        });

        if (Utils.IsWindows())
        {
            Title = $"{Utils.GetVersion()} - {(Utils.IsAdministrator() ? ResUI.RunAsAdmin : ResUI.NotRunAsAdmin)}";
            ThreadPool.RegisterWaitForSingleObject(Program.ProgramStarted, OnProgramStarted, null, -1, false);
            HotkeyManager.Instance.Init(_config, OnHotkeyHandler);
        }
        else
        {
            Title = Utils.GetVersion();
        }

        if (_config.UiItem.AutoHideStartup && Utils.IsWindows())
            WindowState = WindowState.Minimized;

        // Запускаем проверку/синхронизацию управляемой подписки
        _ = InitManagedSubscriptionAsync();
    }

    private async Task InitManagedSubscriptionAsync()
    {
        // Если уже настроено — тихо синхронизируем и показываем имя
        if (await ManagedSubscriptionManager.IsConfigured())
        {
            var username = await ManagedSubscriptionManager.GetUsername();
            if (username != null) txtUsername.Text = username;
            await ManagedSubscriptionManager.SyncOnStartup(_config);
            _profilesView?.ViewModel?.RefreshServers();
        }
    }

    private async void BtnLoadServers_Click(object? sender, RoutedEventArgs e)
    {
        var username = txtUsername.Text?.Trim();
        if (string.IsNullOrEmpty(username))
        {
            ShowUsernameStatus("Введите имя пользователя", isError: true);
            return;
        }

        btnLoadServers.IsEnabled = false;
        btnLoadServers.Content = "...";
        txtUsernameStatus.IsVisible = false;

        var valid = await ManagedSubscriptionManager.ValidateUsername(username);
        if (!valid)
        {
            ShowUsernameStatus("Пользователь не найден", isError: true);
            btnLoadServers.IsEnabled = true;
            btnLoadServers.Content = "Загрузить";
            return;
        }

        await ManagedSubscriptionManager.SetUsername(_config, username);
        ShowUsernameStatus("Загрузка серверов...", isError: false);

        await ManagedSubscriptionManager.SyncOnStartup(_config);
        _profilesView?.ViewModel?.RefreshServers();

        ShowUsernameStatus("Серверы обновлены", isError: false);
        btnLoadServers.IsEnabled = true;
        btnLoadServers.Content = "Загрузить";
    }

    private void ShowUsernameStatus(string msg, bool isError)
    {
        txtUsernameStatus.Text = msg;
        txtUsernameStatus.Foreground = isError
            ? new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FF3B30"))
            : new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#34C759"));
        txtUsernameStatus.IsVisible = true;
    }

    #region Events

    private void OnProgramStarted(object state, bool timeout)
    {
        Dispatcher.UIThread.Post(() => ShowHideWindow(true), DispatcherPriority.Default);
    }

    private async Task DelegateSnackMsg(string content)
    {
        _manager?.Show(new Notification(null, content, NotificationType.Information));
        await Task.CompletedTask;
    }

    private async Task<bool> UpdateViewHandler(EViewAction action, object? obj)
    {
        switch (action)
        {
            case EViewAction.AddServerWindow:
                if (obj is null) return false;
                return await new AddServerWindow((ProfileItem)obj).ShowDialog<bool>(this);
            case EViewAction.AddServer2Window:
                if (obj is null) return false;
                return await new AddServer2Window((ProfileItem)obj).ShowDialog<bool>(this);
            case EViewAction.AddGroupServerWindow:
                if (obj is null) return false;
                return await new AddGroupServerWindow((ProfileItem)obj).ShowDialog<bool>(this);
            case EViewAction.DNSSettingWindow:
                return await new DNSSettingWindow().ShowDialog<bool>(this);
            case EViewAction.RoutingSettingWindow:
                return await new RoutingSettingWindow().ShowDialog<bool>(this);
            case EViewAction.OptionSettingWindow:
                return await new OptionSettingWindow().ShowDialog<bool>(this);
            case EViewAction.GlobalHotkeySettingWindow:
                return await new GlobalHotkeySettingWindow().ShowDialog<bool>(this);
            case EViewAction.SubSettingWindow:
                return await new SubSettingWindow().ShowDialog<bool>(this);
            case EViewAction.FullConfigTemplateWindow:
                return await new FullConfigTemplateWindow().ShowDialog<bool>(this);
            case EViewAction.ScanScreenTask:
                await ScanScreenTaskAsync();
                break;
            case EViewAction.ScanImageTask:
                await ScanImageTaskAsync();
                break;
            case EViewAction.AddServerViaClipboard:
                await AddServerViaClipboardAsync();
                break;
        }
        return await Task.FromResult(true);
    }

    private void OnHotkeyHandler(EGlobalHotkey e)
    {
        switch (e)
        {
            case EGlobalHotkey.ShowForm:
                ShowHideWindow(null);
                break;
            case EGlobalHotkey.SystemProxyClear:
            case EGlobalHotkey.SystemProxySet:
            case EGlobalHotkey.SystemProxyUnchanged:
            case EGlobalHotkey.SystemProxyPac:
                AppEvents.SysProxyChangeRequested.Publish((ESysProxyType)((int)e - 1));
                break;
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_blCloseByUser) return;
        switch (e.CloseReason)
        {
            case WindowCloseReason.OwnerWindowClosing or WindowCloseReason.WindowClosing:
                e.Cancel = true;
                ShowHideWindow(false);
                break;
            case WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown:
                await AppManager.Instance.AppExitAsync(false);
                break;
        }
        base.OnClosing(e);
    }

    private async void MainWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            if (e.Key == Key.V) await AddServerViaClipboardAsync();
        }
        else if (e.Key == Key.F5)
        {
            ViewModel?.Reload();
        }
    }

    private void BtnToggleConnect_Click(object? sender, RoutedEventArgs e)
    {
        ViewModel?.Reload();
    }

    private void BtnTestPingSpeed_Click(object? sender, RoutedEventArgs e)
    {
        _profilesView?.ViewModel?.ServerSpeedtest(ESpeedActionType.Mixedtest);
    }

    private void BtnShowLogs_Click(object? sender, RoutedEventArgs e)
    {
        var win = new LogsWindow();
        win.Show(this);
    }

    #endregion Events

    #region UI

    public void ShowHideWindow(bool? blShow)
    {
        var bl = blShow ?? !AppManager.Instance.ShowInTaskbar;
        if (bl)
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Focus();
        }
        else
        {
            foreach (var ownedWindow in OwnedWindows) ownedWindow.Close();
            Hide();
        }
        AppManager.Instance.ShowInTaskbar = bl;
    }

    protected override void OnLoaded(object? sender, RoutedEventArgs e)
    {
        base.OnLoaded(sender, e);
        if (_config.UiItem.AutoHideStartup) ShowHideWindow(false);
    }

    private void StorageUI()
    {
        ConfigHandler.SaveWindowSizeItem(_config, GetType().Name, Width, Height);
    }

    public async Task AddServerViaClipboardAsync()
    {
        var clipboardData = await AvaUtils.GetClipboardData(this);
        if (clipboardData.IsNotEmpty() && ViewModel != null)
            await ViewModel.AddServerViaClipboardAsync(clipboardData);
    }

    public async Task ScanScreenTaskAsync()
    {
        ShowHideWindow(false);
        await Task.Delay(200);
        var bytes = QRCodeAvaloniaUtils.CaptureScreen();
        if (bytes != null && ViewModel != null) await ViewModel.ScanScreenResult(bytes);
        ShowHideWindow(true);
    }

    private async Task ScanImageTaskAsync()
    {
        var fileName = await UI.OpenFileDialog(this, null);
        if (fileName.IsNullOrEmpty()) return;
        if (ViewModel != null) await ViewModel.ScanImageResult(fileName);
    }

    private void Shutdown(bool obj)
    {
        if (obj is bool b && !_blCloseByUser) _blCloseByUser = b;
        StorageUI();
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            HotkeyManager.Instance.Dispose();
            desktop.Shutdown();
        }
    }

    #endregion UI
}
