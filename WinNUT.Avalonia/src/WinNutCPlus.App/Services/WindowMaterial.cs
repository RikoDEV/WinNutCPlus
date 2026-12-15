using Avalonia.Controls;

namespace WinNutCPlus.App.Services;

/// <summary>
/// Mica where Windows provides it (Windows 11), otherwise a solid Fluent surface. The window must
/// declare <c>TransparencyLevelHint="Mica"</c> and a transparent background.
/// </summary>
public static class WindowMaterial
{
    public static void Apply(Window window, Control solidSurface)
    {
        // Mica is drawn by Windows behind the window, so nothing of ours may cover it.
        void Update() => solidSurface.IsVisible = window.ActualTransparencyLevel != WindowTransparencyLevel.Mica;

        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == TopLevel.ActualTransparencyLevelProperty) Update();
        };
        Update();
    }
}
