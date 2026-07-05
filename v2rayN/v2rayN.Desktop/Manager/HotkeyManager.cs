namespace v2rayN.Desktop.Manager;

public sealed class HotkeyManager
{
    private static readonly Lazy<HotkeyManager> _instance = new(() => new());
    public static HotkeyManager Instance = _instance.Value;

    public bool IsPause { get; set; } = false;

    public void Init(Config config, Action<EGlobalHotkey> updateFunc)
    {
        // GlobalHotKeys removed — hotkey support disabled
    }

    public void Dispose()
    {
        // GlobalHotKeys removed — nothing to dispose
    }
}
