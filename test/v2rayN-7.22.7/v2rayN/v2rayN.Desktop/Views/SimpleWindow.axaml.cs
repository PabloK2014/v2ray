using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using ServiceLib.Helper;
using ServiceLib.Manager;
using ServiceLib.Models;
using ServiceLib.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace v2rayN.Desktop.Views;

public partial class SimpleWindow : Window
{
    private static readonly Color ColorTeal     = Color.Parse("#00F5D4");
    private static readonly Color ColorPurple   = Color.Parse("#8B5CF6");
    private static readonly Color ColorRed      = Color.Parse("#FF3B30");
    private static readonly Color ColorGrey     = Color.Parse("#606070");
    private static readonly string PreferenceFilePath = Utils.GetConfigPath("managed_vpn_preference.txt");

    /// <summary>True when TUN mode is actively running (system proxy is ALWAYS on separately).</summary>
    private bool _isTunRunning = false;

    private MainWindow? _mainWindow;

    public SimpleWindow()
    {
        InitializeComponent();

        this.Opened += SimpleWindow_Opened;

        StatusBarViewModel.Instance
            .WhenAnyValue(x => x.RunningServerDisplay)
            .Subscribe(OnServerDisplayChanged);

        StatusBarViewModel.Instance
            .WhenAnyValue(x => x.SpeedProxyDisplay)
            .Subscribe(OnSpeedChanged);

        StatusBarViewModel.Instance
            .WhenAnyValue(x => x.BlSystemProxySet)
            .Subscribe(OnProxyStateChanged);

        _ = LoadServersAsync();

        AppEvents.ProfilesRefreshRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => { var t = LoadServersAsync(); });

        AppEvents.SetDefaultServerRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => { var t = LoadServersAsync(); });
    }

    // ---------------------------------------------------------------------------
    // System proxy enforcement — ALWAYS on
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Forces the system proxy on. Called on startup and after every toggle.
    /// The system proxy is never turned off by this UI.
    /// </summary>
    private async Task EnforceSystemProxy()
    {
        try
        {
            var config = AppManager.Instance.Config;
            config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedChange;
            // Set via the view-model so SysProxyHandler actually applies it
            StatusBarViewModel.Instance.SystemProxySelected = (int)ESysProxyType.ForcedChange;
            await ConfigHandler.SaveConfig(config);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SimpleWindow.EnforceSystemProxy", ex);
        }
    }

    // ---------------------------------------------------------------------------
    // TUN mode preference persistence
    // ---------------------------------------------------------------------------

    private bool IsTunModePreferred()
    {
        try
        {
            if (File.Exists(PreferenceFilePath))
                return File.ReadAllText(PreferenceFilePath).Trim().Equals("tun", StringComparison.OrdinalIgnoreCase);
        }
        catch { }
        return false;
    }

    private void SetTunModePreferred(bool isTun)
    {
        try { File.WriteAllText(PreferenceFilePath, isTun ? "tun" : "proxy"); }
        catch { }
    }

    // ---------------------------------------------------------------------------
    // Server list
    // ---------------------------------------------------------------------------

    private bool _loadingServers = false;

    private async Task LoadServersAsync()
    {
        _loadingServers = true;
        var config = AppManager.Instance.Config;
        var profiles = await SQLiteHelper.Instance.TableAsync<ProfileItem>()
            .Where(p => p.Port > 0)
            .ToListAsync();

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            ServerList.ItemsSource = profiles;
            var active = profiles.FirstOrDefault(p => p.IndexId == config.IndexId);
            if (active != null)
            {
                ServerList.SelectedItem = active;
                ServerLabel.Text = active.Remarks.IsNullOrEmpty() ? active.Address : active.Remarks;
            }
            _loadingServers = false;
        });
    }

    private async void OnServerSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_loadingServers) return;
        if (ServerList.SelectedItem is not ProfileItem profile) return;
        var config = AppManager.Instance.Config;
        if (profile.IndexId == config.IndexId) return; // уже активен
        await ConfigHandler.SetDefaultServerIndex(config, profile.IndexId);
        ServerLabel.Text = profile.Remarks.IsNullOrEmpty() ? profile.Address : profile.Remarks;
        AppEvents.ReloadRequested.Publish(System.Reactive.Unit.Default);
    }

    // ---------------------------------------------------------------------------
    // Toggle — only affects TUN mode; system proxy is unchanged
    // ---------------------------------------------------------------------------

    private async void OnToggleVpn(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var config = AppManager.Instance.Config;

        if (_isTunRunning)
        {
            // STOP TUN
            config.TunModeItem.EnableTun = false;
            StatusBarViewModel.Instance.EnableTun = false;
            await ConfigHandler.SaveConfig(config);
            AppEvents.ReloadRequested.Publish(System.Reactive.Unit.Default);

            _isTunRunning = false;
            SetTunModePreferred(false);
        }
        else
        {
            // START TUN
            config.TunModeItem.EnableTun = true;
            StatusBarViewModel.Instance.EnableTun = true;
            await ConfigHandler.SaveConfig(config);
            AppEvents.ReloadRequested.Publish(System.Reactive.Unit.Default);

            _isTunRunning = true;
            SetTunModePreferred(true);
        }

        UpdateTunButtonUI();

        // Always keep system proxy on after any change
        await EnforceSystemProxy();
    }

    private void UpdateTunButtonUI()
    {
        if (_isTunRunning)
        {
            ToggleLabel.Text  = "ВЫКЛ TUN";
            ToggleLabel.Foreground = new SolidColorBrush(ColorRed);
            PowerIcon.Stroke  = new SolidColorBrush(ColorRed);
            StatusLabel.Text  = "TUN активен · Прокси включён";
            StatusLabel.Foreground = new SolidColorBrush(ColorTeal);
            GlowRing.Stroke   = new SolidColorBrush(ColorTeal);
            GlowRing.Opacity  = 0.55;
        }
        else
        {
            ToggleLabel.Text  = "ВКЛ TUN";
            ToggleLabel.Foreground = new SolidColorBrush(ColorPurple);
            PowerIcon.Stroke  = new SolidColorBrush(ColorPurple);
            StatusLabel.Text  = "Системный прокси активен";
            StatusLabel.Foreground = new SolidColorBrush(ColorTeal);
            GlowRing.Stroke   = new SolidColorBrush(Color.Parse("#2A2A38"));
            GlowRing.Opacity  = 0.18;
        }
    }

    // ---------------------------------------------------------------------------
    // Status change subscribers
    // ---------------------------------------------------------------------------

    private void OnServerDisplayChanged(string? display)
    {
        if (display.IsNullOrEmpty()) return;
        Dispatcher.UIThread.Post(() =>
        {
            var isRunning = display != "-" && !display!.Contains("0.0.0.0");
            if (isRunning && !_isTunRunning && IsTunModePreferred())
            {
                _isTunRunning = true;
                UpdateTunButtonUI();
            }
        });
    }

    private void OnSpeedChanged(string? speed)
    {
        if (speed.IsNullOrEmpty()) return;
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                // Format: "tag : {up}/s↑ | {down}/s↓"
                var pipeIdx = speed!.IndexOf(" | ", StringComparison.Ordinal);
                if (pipeIdx < 0) return;

                var upPart   = speed.Substring(0, pipeIdx);
                var downPart = speed.Substring(pipeIdx + 3);

                UpSpeed.Text   = ExtractSpeedValue(upPart);
                DownSpeed.Text = ExtractSpeedValue(downPart);
            }
            catch
            {
                UpSpeed.Text   = "—";
                DownSpeed.Text = "—";
            }
        });
    }

    /// <summary>Extracts "1.2 MB" from "proxy : 1.2 MB/s↑" or "1.2 MB/s↓".</summary>
    private static string ExtractSpeedValue(string part)
    {
        var colonIdx = part.IndexOf(": ", StringComparison.Ordinal);
        var value    = colonIdx >= 0 ? part.Substring(colonIdx + 2) : part.Trim();
        var slashIdx = value.IndexOf('/');
        return (slashIdx >= 0 ? value.Substring(0, slashIdx) : value).Trim();
    }

    private void OnProxyStateChanged(bool isSet)
    {
        Dispatcher.UIThread.Post(() =>
        {
            bool active = isSet || _isTunRunning;
            ProxyDot.Fill         = new SolidColorBrush(active ? ColorTeal : ColorRed);
            ProxyLabel.Text       = _isTunRunning
                                    ? "TUN + прокси включены"
                                    : isSet
                                        ? "Системный прокси включён"
                                        : "Системный прокси выключен";
            ProxyLabel.Foreground = new SolidColorBrush(active ? ColorTeal : ColorRed);
        });
    }

    // ---------------------------------------------------------------------------
    // Log viewer
    // ---------------------------------------------------------------------------

    private void OnOpenLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var logDir  = Utils.GetLogPath();
            var today   = DateTime.Now.ToString("yyyy-MM-dd");
            var logFile = Path.Combine(logDir, $"{today}.txt");

            if (!File.Exists(logFile))
            {
                logFile = Directory.GetFiles(logDir, "*.txt")
                              .OrderByDescending(f => f)
                              .FirstOrDefault() ?? string.Empty;
            }

            LogTextBlock.Text = !string.IsNullOrEmpty(logFile) && File.Exists(logFile)
                ? string.Join("\n", ReadLastLines(logFile, 300))
                : "(лог-файл не найден)";

            LogPanel.IsVisible = true;

            Dispatcher.UIThread.Post(() => LogScroller.ScrollToEnd(), DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            LogTextBlock.Text  = $"Ошибка чтения логов: {ex.Message}";
            LogPanel.IsVisible = true;
        }
    }

    private void OnCloseLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => LogPanel.IsVisible = false;

    private static string[] ReadLastLines(string path, int count)
    {
        try
        {
            var all = File.ReadLines(path).ToArray();
            return all.Length <= count ? all : all[(all.Length - count)..];
        }
        catch { return []; }
    }

    // ---------------------------------------------------------------------------
    // Window chrome
    // ---------------------------------------------------------------------------

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void OnMinimize(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void OnClose(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => Hide();

    private void OnOpenSettings(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_mainWindow == null || !_mainWindow.IsVisible)
        {
            _mainWindow ??= new MainWindow();
            _mainWindow.Show();
        }
        else
        {
            _mainWindow.Activate();
        }
    }

    // ---------------------------------------------------------------------------
    // Startup — managed subscription + enforce system proxy
    // ---------------------------------------------------------------------------

    private async void SimpleWindow_Opened(object? sender, EventArgs e)
    {
        this.Opened -= SimpleWindow_Opened;
        await Task.Delay(300);

        var config = AppManager.Instance.Config;

        await UpdateUsernameDisplay();

        // *** ALWAYS enable system proxy on startup — core invariant ***
        await EnforceSystemProxy();

        // Set UI to default (proxy on, TUN off)
        _isTunRunning = false;
        UpdateTunButtonUI();

        try
        {
            if (!await ManagedSubscriptionManager.IsConfigured())
            {
                var setup = new ManagedSubSetupWindow(config);
                setup.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                await setup.ShowDialog(this);
                if (setup.SetupCompleted)
                {
                    await UpdateUsernameDisplay();
                    await SyncSubscriptionAsync(config);
                }
            }
            else
            {
                await SyncSubscriptionAsync(config);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SimpleWindow.ManagedSub", ex);
        }
    }

    private async Task UpdateUsernameDisplay()
    {
        var username = await ManagedSubscriptionManager.GetUsername();
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            UserGreetingLabel.Text = string.IsNullOrEmpty(username)
                ? "привет, гость"
                : $"привет, {username}";
        });
    }

    private async Task SyncSubscriptionAsync(ServiceLib.Models.Configs.Config config)
    {
        try
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                SyncDot.Fill = new SolidColorBrush(Color.Parse("#FFA502"));
                SyncStatusLabel.Text = "обновление...";
                SyncStatusLabel.Foreground = new SolidColorBrush(Color.Parse("#FFA502"));
            });

            using var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            await client.GetAsync($"{ManagedSubscriptionManager.ServerBaseUrl}/check/test-ping");

            await ManagedSubscriptionManager.SyncOnStartup(config);
            await LoadServersAsync();

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                SyncDot.Fill = new SolidColorBrush(Color.Parse("#10B981"));
                SyncStatusLabel.Text = "актуально";
                SyncStatusLabel.Foreground = new SolidColorBrush(Color.Parse("#10B981"));
            });
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SimpleWindow.SyncSubscriptionAsync", ex);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                SyncDot.Fill = new SolidColorBrush(Color.Parse("#EF4444"));
                SyncStatusLabel.Text = "сервер оффлайн";
                SyncStatusLabel.Foreground = new SolidColorBrush(Color.Parse("#EF4444"));
                // Keep proxy active status — window stays open
                StatusLabel.Text = "Прокси активен · Сервер оффлайн";
            });
        }

        // Re-enforce system proxy after sync regardless of outcome
        await EnforceSystemProxy();
    }

    private async void OnChangeUser(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var config = AppManager.Instance.Config;
        var setup  = new ManagedSubSetupWindow(config);
        setup.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        await setup.ShowDialog(this);
        if (setup.SetupCompleted)
        {
            await UpdateUsernameDisplay();
            await SyncSubscriptionAsync(config);
        }
    }
}
