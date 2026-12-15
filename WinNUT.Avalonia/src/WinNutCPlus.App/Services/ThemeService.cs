using Avalonia;
using Avalonia.Styling;
using FluentAvalonia.Styling;

namespace WinNutCPlus.App.Services;

/// <summary>Applies the theme setting (0 = follow Windows, 1 = light, 2 = dark).</summary>
public static class ThemeService
{
    public static void Apply(int mode)
    {
        if (Application.Current is not { } app) return;

        if (app.Styles.OfType<FluentAvaloniaTheme>().FirstOrDefault() is { } theme)
        {
            // Left on, the theme would override an explicit light/dark choice with the system's.
            theme.PreferSystemTheme = mode == 0;
        }

        app.RequestedThemeVariant = mode switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }
}
