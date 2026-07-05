namespace ServiceLib.Manager;

/// <summary>
/// Manages a "managed" subscription tied to a username.
/// On first run the UI asks for a username, then this class
/// creates/updates a SubItem pointing to the configured server.
/// On every subsequent start it refreshes the sub silently.
/// </summary>
public static class ManagedSubscriptionManager
{
    // URL of your panel server — change before building
    public static readonly string ServerBaseUrl = "http://localhost:5000";

    // Key used to store the chosen username in the config remarks of the managed sub
    private const string ManagedSubRemarks = "__managed__";

    /// <summary>
    /// Returns true if a managed subscription is already registered.
    /// </summary>
    public static async Task<bool> IsConfigured()
    {
        var items = await AppManager.Instance.SubItems();
        return items.Any(s => s.Remarks == ManagedSubRemarks);
    }

    /// <summary>
    /// Returns the stored username or null if not configured yet.
    /// </summary>
    public static async Task<string?> GetUsername()
    {
        var items = await AppManager.Instance.SubItems();
        var sub = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);
        return sub?.Memo; // We store the username in the Memo field
    }

    /// <summary>
    /// Checks with the server whether the username exists.
    /// Returns true on 200, false on 404 or any network error.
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
    /// Creates (or updates) the managed SubItem for the given username.
    /// Called once after the user enters their name.
    /// </summary>
    public static async Task SetUsername(Config config, string username)
    {
        var items = await AppManager.Instance.SubItems();
        var existing = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);

        var encoded = Uri.EscapeDataString(username);
        var subUrl = $"{ServerBaseUrl}/sub/{encoded}";

        if (existing != null)
        {
            // Update URL in case server address changed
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
                AutoUpdateInterval = 60, // auto-refresh every 60 minutes
            };
            await SQLiteHelper.Instance.InsertAsync(sub);
        }
    }

    /// <summary>
    /// Silently refreshes the managed subscription.
    /// Should be called on each app startup after the user is configured.
    /// </summary>
    public static async Task SyncOnStartup(Config config)
    {
        var items = await AppManager.Instance.SubItems();
        var sub = items.FirstOrDefault(s => s.Remarks == ManagedSubRemarks);
        if (sub == null)
        {
            return;
        }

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
