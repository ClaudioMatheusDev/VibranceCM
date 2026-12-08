using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VibranceCM.Core.Monitoring;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace VibranceCM;

/// <summary>Programa aberto como aparece na lista de escolha.</summary>
public sealed class RunningAppItem
{
    public RunningAppItem(RunningApp app)
    {
        App = app;
        Icon = IconHelper.GetExeIcon(app.ExecutablePath);
    }

    public RunningApp App { get; }
    public string Name => App.ExecutableName;
    public string? Path => App.ExecutablePath;
    public string Details => App.ExecutablePath is null ? $"{App.WindowTitle} · protegido (só o nome)" : App.WindowTitle;
    public ImageSource? Icon { get; }
    public Visibility PlaceholderVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>Lista os programas abertos para adicionar um jogo com um clique.</summary>
public partial class RunningAppsWindow : FluentWindow
{
    private List<RunningAppItem> _all = new();

    public RunningAppsWindow()
    {
        InitializeComponent();
        SystemThemeWatcher.Watch(this);
        Loaded += (_, _) => LoadApps();
    }

    public RunningApp? SelectedApp => (AppsList.SelectedItem as RunningAppItem)?.App;

    private void LoadApps()
    {
        Cursor = Cursors.Wait;
        _all = RunningApps.List().Select(a => new RunningAppItem(a)).ToList();
        ApplyFilter();
        Cursor = null;
        SearchBox.Focus();
    }

    private void ApplyFilter()
    {
        string term = SearchBox.Text.Trim();
        AppsList.ItemsSource = string.IsNullOrEmpty(term)
            ? _all
            : _all.Where(a => a.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                              a.App.WindowTitle.Contains(term, StringComparison.CurrentCultureIgnoreCase)).ToList();
        AddButton.IsEnabled = AppsList.SelectedItem is not null;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (AppsList is not null) ApplyFilter();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        AddButton.IsEnabled = AppsList.SelectedItem is not null;

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (AppsList.SelectedItem is not null) DialogResult = true;
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => LoadApps();

    private void OnAddClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
