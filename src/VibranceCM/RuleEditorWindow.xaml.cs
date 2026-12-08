using System.IO;
using System.Windows;
using System.Windows.Controls;
using VibranceCM.Core.Display;
using VibranceCM.Core.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace VibranceCM;

/// <summary>Janela para criar ou editar a regra de um jogo.</summary>
public partial class RuleEditorWindow : FluentWindow
{
    private bool _nameIsAutomatic;

    /// <param name="rule">Regra existente ou pré-preenchida; null para começar vazia.</param>
    /// <param name="isNew">Define o título (Adicionar/Editar).</param>
    /// <param name="minPercent">Menor vibrância que a GPU aceita.</param>
    /// <param name="modes">Resoluções suportadas pelos monitores.</param>
    public RuleEditorWindow(AppRule? rule, bool isNew, int minPercent, IReadOnlyList<DisplayMode> modes)
    {
        InitializeComponent();
        SystemThemeWatcher.Watch(this);

        Title = isNew ? "Adicionar jogo" : "Editar jogo";
        TitleBarControl.Title = Title;

        Rule = rule is null ? new AppRule() : new AppRule
        {
            Name = rule.Name,
            ExecutablePath = rule.ExecutablePath,
            Level = rule.Level,
            Enabled = rule.Enabled,
            Resolution = rule.Resolution,
        };

        LevelHint.Text = minPercent > 0
            ? $"50% é o padrão do driver. Esta GPU não aceita menos que {minPercent}%."
            : "50% é o padrão do driver; abaixo disso a imagem fica menos saturada.";

        var options = modes.ToList();
        if (Rule.Resolution is not null && !options.Contains(Rule.Resolution)) options.Insert(0, Rule.Resolution);
        ResolutionBox.ItemsSource = options;
        ResolutionBox.SelectedItem = Rule.Resolution ?? options.FirstOrDefault();
        ResolutionSwitch.IsChecked = Rule.Resolution is not null;
        ResolutionSwitch.IsEnabled = options.Count > 0;
        ResolutionBox.IsEnabled = ResolutionSwitch.IsChecked == true;

        _nameIsAutomatic = isNew && string.IsNullOrEmpty(rule?.Name);
        PathBox.Text = Rule.ExecutablePath;
        NameBox.Text = Rule.Name;
        _nameIsAutomatic = isNew && string.IsNullOrEmpty(rule?.Name) || NameBox.Text == Path.GetFileNameWithoutExtension(PathBox.Text);
        LevelSlider.Value = Math.Clamp(Rule.Level, 0, 100);
        LevelText.Text = $"{(int)LevelSlider.Value}%";
        EnabledSwitch.IsChecked = Rule.Enabled;
        UpdateHeader();
    }

    public AppRule Rule { get; }

    private void UpdateHeader()
    {
        HeaderName.Text = string.IsNullOrWhiteSpace(NameBox.Text) ? "Novo jogo" : NameBox.Text;
        var icon = IconHelper.GetExeIcon(PathBox.Text.Trim());
        ExeIcon.Source = icon;
        ExePlaceholder.Visibility = icon is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPathChanged(object sender, TextChangedEventArgs e)
    {
        if (NameBox is null) return; // ainda montando a janela
        if (_nameIsAutomatic || string.IsNullOrWhiteSpace(NameBox.Text))
        {
            NameBox.Text = Path.GetFileNameWithoutExtension(PathBox.Text.Trim());
            _nameIsAutomatic = true;
        }
        UpdateHeader();
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (HeaderName is null) return;
        // Se o usuário digitou um nome diferente do automático, para de sobrescrever.
        if (NameBox.IsKeyboardFocusWithin) _nameIsAutomatic = false;
        UpdateHeader();
    }

    private void OnLevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (LevelText is not null) LevelText.Text = $"{(int)Math.Round(e.NewValue)}%";
    }

    private void OnResolutionSwitchClick(object sender, RoutedEventArgs e) =>
        ResolutionBox.IsEnabled = ResolutionSwitch.IsChecked == true;

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Escolha o executável do jogo",
            Filter = "Programas (*.exe)|*.exe",
            FileName = File.Exists(PathBox.Text) ? PathBox.Text : string.Empty,
        };
        if (dialog.ShowDialog(this) == true) PathBox.Text = dialog.FileName;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        string path = PathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            await new Wpf.Ui.Controls.MessageBox
            {
                Title = "Falta o executável",
                Content = "Escolha o executável do jogo ou digite o nome dele (ex.: cs2.exe).",
                CloseButtonText = "OK",
            }.ShowDialogAsync();
            return;
        }
        // A regra casa pelo nome do .exe; aceita "cs2" e completa a extensão.
        if (!Path.HasExtension(path)) path += ".exe";

        Rule.ExecutablePath = path;
        Rule.Name = string.IsNullOrWhiteSpace(NameBox.Text) ? Path.GetFileNameWithoutExtension(path) : NameBox.Text.Trim();
        Rule.Level = (int)Math.Round(LevelSlider.Value);
        Rule.Enabled = EnabledSwitch.IsChecked == true;
        Rule.Resolution = ResolutionSwitch.IsChecked == true ? ResolutionBox.SelectedItem as DisplayMode : null;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
