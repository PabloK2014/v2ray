namespace ServiceLib.Manager;

/// <summary>
/// Manages a "managed" subscription tied to a username.
/// On first run the UI asks for a username, then this class
/// creates/updates a SubItem pointing to the configured server.
/// On every subsequent start it refreshes the sub silently.
/// </summary>
public static class ManagedSubscriptionManager
{
    // URL панели — замени перед сборкой на свой адрес
    public static readonly string ServerBaseUrl = "http://localhost:5000";

    private const string ManagedSubRemarks = "__managed__";

    public static async Task<bool> IsConfigured()
    {
        var items = await AppManager.Instance.SubItems();
        return items.Any(s => s.Remarks == ManagedSubRemarks);
    }

    public static async Task<string?> GetUsername()
    {
        var items = await AppManager.Instance.SubItems();
        var sub = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);
        return sub?.Memo;
    }

    /// <summary>
    /// Проверяет существование пользователя на сервере.
    /// Возвращает true если 200, false если 404 или сеть недоступна.
    /// </summary>
    public static async Task<bool> ValidateUsername(string username)
    {
        try
        {
            using var client = new System.Net.Http.HttpClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            var encoded = Uri.EscapeDataString(username);
            var response = await client.GetAsync($"{ServerBaseUrl}/check/{encoded}");
            return response.StatusCode == System.Net.HttpStatusCode.OK;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Создаёт или обновляет подписку для указанного имени.
    /// </summary>
    public static async Task SetUsername(Config config, string username)
    {
        var items = await AppManager.Instance.SubItems();
        var existing = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);

        var encoded = Uri.EscapeDataString(username);
        var subUrl = $"{ServerBaseUrl}/sub/{encoded}";

        if (existing != null)
        {
            existing.Url = subUrl;
            existing.Memo = username;
            await SQLiteHelper.Instance.UpdateAsync(existing);
        }
        else
        {
            var sub = new SubItem
            {
                Id = Utils.GetGuid(false),
                Remarks = ManagedSubRemarks,
                Url = subUrl,
                Memo = username,
                Enabled = true,
                AutoUpdateInterval = 60,
            };
            await SQLiteHelper.Instance.InsertAsync(sub);
        }
    }

    /// <summary>
    /// Тихое обновление подписки при запуске приложения.
    /// </summary>
    public static async Task SyncOnStartup(Config config)
    {
        var items = await AppManager.Instance.SubItems();
        var sub = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);
        if (sub == null) return;

        await SubscriptionHandler.UpdateProcess(
            config,
            sub.Id,
            blProxy: false,
            updateFunc: (_, msg) =>
            {
                Logging.SaveLog($"[ManagedSub] {msg}");
                return Task.CompletedTask;
            });
    }
}
