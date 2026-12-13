using Avalonia.Controls;

namespace WinNutCPlus.App.Views;

/// <summary>Progress and outcome of a manually requested update check.</summary>
public partial class UpdateStatusWindow : Window
{
    public UpdateStatusWindow()
    {
        InitializeComponent();

        this.FindControl<Button>("CloseButton")!.Click += (_, _) => Close();
    }

    public void ShowResult(string message, string detail)
    {
        this.FindControl<TextBlock>("MessageText")!.Text = message;
        this.FindControl<ProgressBar>("Busy")!.IsVisible = false;

        var detailText = this.FindControl<TextBlock>("DetailText")!;
        detailText.Text = detail;
        detailText.IsVisible = true;
    }
}
