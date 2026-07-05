using ServiceLib.Manager;

namespace v2rayN.Desktop.Views;

public partial class UserSetupWindow : Window
{
    private readonly Config _config;

    public UserSetupWindow(Config config)
    {
        InitializeComponent();
        _config = config;

        txtUsername.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) _ = TryConfirmAsync();
        };
        btnConfirm.Click += (_, _) => _ = TryConfirmAsync();
    }

    private async Task TryConfirmAsync()
    {
        var username = txtUsername.Text?.Trim();
        if (string.IsNullOrEmpty(username))
        {
            ShowError("Введите имя пользователя");
            return;
        }

        btnConfirm.IsEnabled = false;
        btnConfirm.Content = "Проверка...";
        txtError.IsVisible = false;

        var valid = await ManagedSubscriptionManager.ValidateUsername(username);
        if (!valid)
        {
            ShowError("Пользователь не найден. Проверьте имя или подключение.");
            btnConfirm.IsEnabled = true;
            btnConfirm.Content = "Войти";
            return;
        }

        await ManagedSubscriptionManager.SetUsername(_config, username);
        Close(true);
    }

    private void ShowError(string msg)
    {
        txtError.Text = msg;
        txtError.IsVisible = true;
    }
}
