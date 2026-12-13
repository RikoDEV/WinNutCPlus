using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using WinNutCPlus.App.Services;
using WinNutCPlus.App.ViewModels;

namespace WinNutCPlus.App.Views;

/// <summary>Release name, changelog and download progress, shown inside the update dialog.</summary>
public partial class UpdateAvailableView : UserControl
{
    public UpdateAvailableView()
    {
        InitializeComponent();
    }

    public UpdateAvailableView(UpdateAvailableViewModel viewModel) : this()
    {
        DataContext = viewModel;

        viewModel.DownloadCompleted += path =>
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            Environment.Exit(0);
        };
    }

    // Rendered once attached, when the theme's brushes can be looked up.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is not UpdateAvailableViewModel viewModel) return;

        this.FindControl<ContentControl>("ChangeLogHost")!.Content = MarkdownRenderer.Render(
            viewModel.ChangeLog, GetBrush("TextFillColorPrimaryBrush", Colors.White),
            GetBrush("ControlFillColorSecondaryBrush", Color.Parse("#2A2B30")),
            GetBrush("AccentTextFillColorPrimaryBrush", Color.Parse("#4CA0F5")));
    }

    private IBrush GetBrush(string resourceKey, Color fallback)
    {
        if (this.TryFindResource(resourceKey, ActualThemeVariant, out var value) && value is IBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(fallback);
    }
}
