using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using VibranceCM.Core.Settings;

namespace VibranceCM;

/// <summary>Uma regra de jogo como aparece na lista da janela principal.</summary>
public sealed class RuleItem : INotifyPropertyChanged
{
    private readonly Action _onChanged;

    public RuleItem(AppRule rule, Action onChanged)
    {
        Rule = rule;
        _onChanged = onChanged;
        Icon = IconHelper.GetExeIcon(rule.ExecutablePath);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppRule Rule { get; }

    public string Name => Rule.Name;

    public string ExecutablePath => Rule.ExecutablePath;

    /// <summary>Nome do .exe e a pasta, mais legível que o caminho inteiro.</summary>
    public string ExecutableText
    {
        get
        {
            string? folder = Path.GetDirectoryName(Rule.ExecutablePath);
            return string.IsNullOrEmpty(folder) ? Rule.FileName : $"{Rule.FileName} — {folder}";
        }
    }

    public ImageSource? Icon { get; }

    public Visibility PlaceholderVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

    public string LevelText => $"{Rule.Level}%";

    public string ResolutionText => Rule.Resolution?.ToString() ?? string.Empty;

    public Visibility ResolutionVisibility => Rule.Resolution is null ? Visibility.Collapsed : Visibility.Visible;

    public double ContentOpacity => Rule.Enabled ? 1.0 : 0.5;

    public bool Enabled
    {
        get => Rule.Enabled;
        set
        {
            if (Rule.Enabled == value) return;
            Rule.Enabled = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ContentOpacity)));
            _onChanged();
        }
    }
}
