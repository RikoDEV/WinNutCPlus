using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using WinNutCPlus.App.Services;

namespace WinNutCPlus.App.Views;

/// <summary>The status panel that opens next to the tray icon and closes when it loses focus.</summary>
public partial class TrayFlyoutWindow : Window
{
    private const int ScreenMargin = 12;
    private long _hiddenAt;

    public event Action? OpenRequested;
    public event Action? SettingsRequested;

    public TrayFlyoutWindow()
    {
        InitializeComponent();
        WindowMaterial.Apply(this, this.FindControl<Border>("SolidSurface")!);

        this.FindControl<Button>("OpenButton")!.Click += (_, _) => { Hide(); OpenRequested?.Invoke(); };
        this.FindControl<Button>("SettingsButton")!.Click += (_, _) => { Hide(); SettingsRequested?.Invoke(); };

        Deactivated += (_, _) => Dismiss();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Dismiss();
        };
        Opened += (_, _) => RoundCorners();
        // The height follows the content (connected or not), so re-anchor to the taskbar when it changes.
        SizeChanged += (_, _) => Reposition();
    }

    public void Toggle()
    {
        // Clicking the tray icon deactivates an open flyout first, which has already hidden it.
        if (IsVisible || Environment.TickCount64 - _hiddenAt < 250)
        {
            Dismiss();
            return;
        }

        Show();
        Activate();
        Dispatcher.UIThread.Post(Reposition, DispatcherPriority.Loaded);
    }

    private void Dismiss()
    {
        if (!IsVisible) return;
        _hiddenAt = Environment.TickCount64;
        Hide();
    }

    private void Reposition()
    {
        if (Screens.Primary is not { } screen) return;

        var area = screen.WorkingArea;
        var size = PixelSize.FromSize(ClientSize, screen.Scaling);
        var margin = (int)(ScreenMargin * screen.Scaling);

        // Next to the taskbar: bottom right unless it has been moved to the top or the left.
        var x = area.X > screen.Bounds.X ? area.X + margin : area.Right - size.Width - margin;
        var y = area.Y > screen.Bounds.Y ? area.Y + margin : area.Bottom - size.Height - margin;
        Position = new PixelPoint(x, y);
    }

    private void RoundCorners()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        if (TryGetPlatformHandle()?.Handle is not { } hwnd) return;

        var round = 2; // DWMWCP_ROUND
        _ = DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
