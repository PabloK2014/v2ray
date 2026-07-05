namespace v2rayN.Desktop.Manager;

/// <summary>
/// Stub — GlobalHotKeys submodule not available, hotkeys are disabled.
/// </summary>
public sealed class HotkeyManager
{
    private static readonly Lazy<HotkeyManager> _instance = new(() => new());
    public static HotkeyManager Instance = _instance.Value;

    public bool IsPause { get; set; } = false;

    public void Init(Config config, Action<EGlobalHotkey> updateFunc) { }

    public void Dispose() { }
}
