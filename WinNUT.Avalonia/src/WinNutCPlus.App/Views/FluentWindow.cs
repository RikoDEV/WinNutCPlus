using Avalonia.Controls;
using FluentAvalonia.UI.Windowing;
using WinNutCPlus.App.Services;

namespace WinNutCPlus.App.Views;

/// <summary>Common setup of the popup windows that can appear without the main window.</summary>
internal static class FluentWindow
{
    public static void Setup(FAAppWindow window)
    {
        WindowMaterial.Apply(window, window.FindControl<Border>("SolidSurface")!);
        window.TitleBar.ExtendsContentIntoTitleBar = true;
        window.TitleBar.Height = 32;
        // Window.Icon (taskbar) is hidden by FAAppWindow.Icon, which is only its title bar image.
        ((Window)window).Icon = IconProvider.BaseAppIcon;
    }
}
