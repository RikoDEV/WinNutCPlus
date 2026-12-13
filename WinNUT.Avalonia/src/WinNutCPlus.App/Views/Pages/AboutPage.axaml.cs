using System.Reflection;
using Avalonia.Controls;

namespace WinNutCPlus.App.Views.Pages;

public partial class AboutPage : UserControl
{
    public AboutPage()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        this.FindControl<TextBlock>("VersionText")!.Text = version;
        this.FindControl<Button>("CheckNowButton")!.Click += (_, _) => CheckForUpdatesRequested?.Invoke();
    }

    /// <summary>Raised by the "check now" button.</summary>
    public event Action? CheckForUpdatesRequested;
}
