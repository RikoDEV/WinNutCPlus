using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Windowing;
using WinNutCPlus.App.Services;
using WinNutCPlus.App.ViewModels;
using WinNutCPlus.App.Views.Pages;

namespace WinNutCPlus.App.Views;

/// <summary>The title bar, search box, navigation and save bar around the pages in Views/Pages.</summary>
public partial class MainWindow : FAAppWindow
{
    private readonly List<FANavigationViewItem> _navItems;
    private readonly FANavigationView _nav;
    private readonly Panel _pageHost;
    private readonly ScrollViewer _pageScroller;
    private readonly AutoCompleteBox _searchBox;
    private readonly VariablesPage _variablesPage;
    private MainWindowViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        WindowMaterial.Apply(this, this.FindControl<Border>("SolidSurface")!);

        TitleBar.ExtendsContentIntoTitleBar = true;
        TitleBar.Height = 48;

        _nav = this.FindControl<FANavigationView>("Nav")!;
        _pageHost = this.FindControl<Panel>("PageHost")!;
        _pageScroller = this.FindControl<ScrollViewer>("PageScroller")!;
        _searchBox = this.FindControl<AutoCompleteBox>("SearchBox")!;
        _variablesPage = _pageHost.Children.OfType<VariablesPage>().Single();

        _navItems = _nav.MenuItems.Cast<object>().Concat(_nav.FooterMenuItems.Cast<object>())
            .OfType<FANavigationViewItem>().ToList();
        // Same order as the items and the pages in the XAML.
        var glyphs = new[] { "", "", "", "", "", "", "" };
        for (var i = 0; i < _navItems.Count; i++)
            _navItems[i].IconSource = GlyphExtension.Source(glyphs[i]);

        _nav.SelectionChanged += (_, e) =>
        {
            if (e.SelectedItem is FANavigationViewItem item) ShowPage(_navItems.IndexOf(item));
        };
        // The pane toggle is only needed once the pane has collapsed.
        _nav.DisplayModeChanged += (_, e) => _nav.IsPaneToggleButtonVisible = e.DisplayMode != FANavigationViewDisplayMode.Expanded;
        _nav.IsPaneToggleButtonVisible = false;
        var titlePanel = this.FindControl<StackPanel>("TitlePanel")!;
        SizeChanged += (_, e) => titlePanel.IsVisible = e.NewSize.Width >= 760;
        _nav.SelectedItem = _navItems[0];

        SetUpSearch();
    }

    /// <summary>Selects the page whose navigation item has this tag.</summary>
    public void Navigate(string tag) => _nav.SelectedItem = _navItems.First(item => (string?)item.Tag == tag);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not MainWindowViewModel viewModel || ReferenceEquals(viewModel, _viewModel)) return;
        _viewModel = viewModel;

        var settings = new PreferencesViewModel(viewModel.Host);
        foreach (var page in _pageHost.Children.Where(p => p is not (DashboardPage or VariablesPage)))
            page.DataContext = settings;

        var saveBar = this.FindControl<Border>("SaveBar")!;
        saveBar.DataContext = settings;
        settings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PreferencesViewModel.IsModified)) saveBar.IsVisible = settings.IsModified;
        };
        settings.Saved += async () =>
        {
            await viewModel.ReapplyConnectionSettingsAsync();
            Dispatcher.UIThread.Post(RefreshVariablesPage);
        };
        settings.RestartRequested += RestartApplication;

        _pageHost.Children.OfType<AboutPage>().Single().CheckForUpdatesRequested +=
            () => viewModel.CheckForUpdatesCommand.Execute(null);

        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainWindowViewModel.IsConnected)) RefreshVariablesPage();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && _variablesPage is not null) RefreshVariablesPage();
    }

    private void RefreshVariablesPage() => _variablesPage.Show(
        IsVisible && _variablesPage.IsVisible && _viewModel is { IsConnected: true } ? _viewModel.CurrentDevice : null);

    private void ShowPage(int index)
    {
        for (var i = 0; i < _pageHost.Children.Count; i++)
            _pageHost.Children[i].IsVisible = i == index;

        _pageScroller.Offset = default;
        RefreshVariablesPage();
    }

    /// <summary>Relaunches the app as a fresh process and exits this one. Most localized text is resolved
    /// once, when a window is built, and relaunching while this instance still runs would only
    /// re-activate it (single-instance mutex).</summary>
    private static void RestartApplication()
    {
        try
        {
            if (Environment.ProcessPath is { } path) Process.Start(path);
        }
        catch
        {
            // Best-effort; if relaunch fails the user can still start the app manually.
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private sealed record SearchResult(string Text, string Page, int PageIndex, Control Target)
    {
        public override string ToString() => Text;
    }

    private void SetUpSearch()
    {
        _searchBox.ItemTemplate = new FuncDataTemplate<SearchResult>((result, _) => new StackPanel
        {
            Children =
            {
                new TextBlock { Text = result?.Text, Classes = { "body" } },
                new TextBlock { Text = result?.Page, Classes = { "caption", "secondary" } },
            },
        });
        // Collected as the user types, so it always reflects the pages as they are now.
        _searchBox.AsyncPopulator = (_, _) => Task.FromResult<IEnumerable<object>>(CollectSearchResults());
        _searchBox.DropDownClosed += (_, _) => OpenSearchResult();
        _searchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) OpenSearchResult();
        };
    }

    private List<SearchResult> CollectSearchResults()
    {
        var results = new List<SearchResult>();
        for (var i = 0; i < _pageHost.Children.Count; i++)
        {
            var page = _navItems[i].Content?.ToString() ?? "";
            foreach (var control in _pageHost.Children[i].GetLogicalDescendants().OfType<Control>())
            {
                var text = control switch
                {
                    FASettingsExpander expander => expander.Header as string,
                    FASettingsExpanderItem item => item.Content as string,
                    _ => null,
                };
                if (!string.IsNullOrWhiteSpace(text)) results.Add(new SearchResult(text, page, i, control));
            }
        }
        return results;
    }

    private void OpenSearchResult()
    {
        if (_searchBox.SelectedItem is not SearchResult result) return;

        _searchBox.SelectedItem = null;
        _nav.SelectedItem = _navItems[result.PageIndex];
        foreach (var expander in result.Target.GetLogicalAncestors().OfType<FASettingsExpander>())
            expander.IsExpanded = true;

        // After the page has been shown and laid out, so there is a position to scroll to.
        Dispatcher.UIThread.Post(() =>
        {
            _searchBox.Text = "";
            result.Target.BringIntoView();
            result.Target.Focus(NavigationMethod.Directional);
        }, DispatcherPriority.Background);
    }
}
