using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using WinNutCPlus.App.ViewModels;
using WinNutCPlus.Core.Device;

namespace WinNutCPlus.App.Views.Pages;

/// <summary>The UPS variable browser. Holds a <see cref="ListVarViewModel"/> only while on screen,
/// so its live refresh doesn't keep polling the server from a hidden page.</summary>
public partial class VariablesPage : UserControl
{
    private UpsDevice? _device;

    public VariablesPage()
    {
        InitializeComponent();
    }

    /// <summary>Browses <paramref name="device"/>'s variables; null releases the current one.</summary>
    public async void Show(UpsDevice? device)
    {
        if (ReferenceEquals(device, _device)) return;
        _device = device;

        (DataContext as ListVarViewModel)?.Dispose();
        DataContext = null;

        var notConnected = this.FindControl<FAInfoBar>("NotConnected")!;
        var error = this.FindControl<FAInfoBar>("LoadError")!;
        notConnected.IsOpen = device is null;
        error.IsOpen = false;
        this.FindControl<Grid>("Browser")!.IsVisible = device is not null;
        if (device is null) return;

        var viewModel = new ListVarViewModel(device);
        viewModel.RequestClipboardCopy += async text =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
        };
        viewModel.RequestSaveFile += () => SaveAsync(viewModel);
        DataContext = viewModel;

        try
        {
            await viewModel.LoadAsync();
            if (!ReferenceEquals(DataContext, viewModel))
            {
                viewModel.Dispose(); // left the page while loading
                return;
            }

            // Open the UPS root so the variable groups are visible straight away.
            var tree = this.FindControl<TreeView>("Tree")!;
            Dispatcher.UIThread.Post(() =>
            {
                if (viewModel.Roots.FirstOrDefault() is { } root && tree.ContainerFromItem(root) is TreeViewItem item)
                {
                    item.IsExpanded = true;
                }
            }, DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            error.Message = ex.Message;
            error.IsOpen = true;
        }
    }

    private async Task SaveAsync(ListVarViewModel viewModel)
    {
        if (TopLevel.GetTopLevel(this) is not { } topLevel) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "winnut-vars.txt",
            FileTypeChoices = new[] { new FilePickerFileType("Text files") { Patterns = new[] { "*.txt" } } },
        });

        if (file is null) return;

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(viewModel.SerializeAll());
    }
}
