namespace Pinger.Desktop;

internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int HotkeyId = 0x5049; // "PI"
    private const uint VkP = 0x50;

    public bool IsRegistered { get; private set; }
    public event EventHandler? HotkeyPressed;

    public HotkeyWindow()
    {
        var cp = new CreateParams
        {
            Caption = "PingerDesktopHotkeySink"
        };
        CreateHandle(cp);
    }

    public bool Register()
    {
        if (Handle == IntPtr.Zero) return false;
        Unregister();
        IsRegistered = NativeMethods.RegisterHotKey(
            Handle,
            HotkeyId,
            NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
            VkP);
        return IsRegistered;
    }

    public void Unregister()
    {
        if (IsRegistered && Handle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            IsRegistered = false;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Unregister();
        if (Handle != IntPtr.Zero)
        {
            DestroyHandle();
        }
    }
}
