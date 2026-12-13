using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;
using WinNutCPlus.App.Localization;
using WinNutCPlus.App.ViewModels;

namespace WinNutCPlus.App.Views;

/// <summary>The content dialogs of the update check.</summary>
public static class UpdateDialogs
{
    public static FAContentDialog Checking() => new()
    {
        Title = Localize.Get("UpdateChecking"),
        Content = new ProgressBar { IsIndeterminate = true, MinWidth = 0 },
        CloseButtonText = Localize.Get("UpdateCloseButton"),
        DefaultButton = FAContentDialogButton.Close,
    };

    /// <summary>Turns the "checking" dialog into the outcome of the check.</summary>
    public static void ShowResult(FAContentDialog dialog, string message, string detail)
    {
        dialog.Title = message;
        dialog.Content = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap };
    }

    public static FAContentDialog Available(UpdateAvailableViewModel viewModel)
    {
        var dialog = new FAContentDialog
        {
            Title = Localize.Get("UpdateAvailableTitle"),
            Content = new UpdateAvailableView(viewModel),
            PrimaryButtonText = Localize.Get("UpdateButtonLabel"),
            SecondaryButtonText = Localize.Get("UpdateVisitPage"),
            CloseButtonText = Localize.Get("UpdateCloseButton"),
            DefaultButton = FAContentDialogButton.Primary,
        };

        // Neither button may close the dialog: the download reports its progress in it.
        dialog.PrimaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            dialog.IsPrimaryButtonEnabled = false;
            viewModel.UpdateCommand.Execute(null);
        };
        dialog.SecondaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            Process.Start(new ProcessStartInfo(viewModel.HtmlUrl) { UseShellExecute = true });
        };

        return dialog;
    }
}
