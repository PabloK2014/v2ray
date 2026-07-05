using Avalonia.Controls;
using Avalonia.Interactivity;
using ServiceLib.Manager;

namespace v2rayN.Desktop.Views;

public partial class ManagedSubSetupWindow : Window
{
    private readonly ServiceLib.Models.Configs.Config _config;

    public bool SetupCompleted { get; private set; }

    // Parameterless constructor required by Avalonia XAML loader
    public ManagedSubSetupWindow() : this(AppManager.Instance.Config) { }

    public ManagedSubSetupWindow(ServiceLib.Models.Configs.Config config)
    {
        InitializeComponent();
        _config = config;

        UsernameBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
                OnConnect(this, new RoutedEventArgs());
        };
    }

    private async void OnConnect(object? sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(username))
        {
            ShowError("Введи имя пользователя.");
            return;
        }

        ConnectBtn.IsEnabled = false;
        ConnectBtn.Content = "Проверяем...";
        ErrorText.IsVisible = false;

        try
        {
            var valid = await ManagedSubscriptionManager.ValidateUsername(username);
            if (!valid)
            {
                ShowError($"Пользователь \"{username}\" не найден на сервере. Сохранено локально — синхронизация произойдёт позже.");
                // Сохраняем имя даже если сервер недоступен
                await ManagedSubscriptionManager.SetUsername(_config, username);
                SetupCompleted = true;
                await Task.Delay(1500);
                Close();
                return;
            }

            await ManagedSubscriptionManager.SetUsername(_config, username);
            SetupCompleted = true;
            Close();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("ManagedSubSetupWindow.OnConnect", ex);
            ShowError($"Ошибка: {ex.Message}");
            ConnectBtn.IsEnabled = true;
            ConnectBtn.Content = "Подключиться";
        }
    }

    private void ShowError(string msg)
    {
        ErrorText.Text = msg;
        ErrorText.IsVisible = true;
    }
}
