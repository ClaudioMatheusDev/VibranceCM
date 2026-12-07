using VibranceCM.Core.Monitoring;

namespace VibranceCM.Core.Settings;

public static class RuleMatcher
{
    /// <summary>
    /// Procura a regra do programa em primeiro plano: primeiro pelo caminho completo,
    /// depois só pelo nome do .exe (útil quando o jogo muda de pasta ou o caminho não pode ser lido).
    /// </summary>
    public static AppRule? Find(IEnumerable<AppRule> rules, ForegroundInfo? foreground)
    {
        if (foreground is null) return null;
        var enabled = rules.Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.ExecutablePath)).ToList();

        if (!string.IsNullOrEmpty(foreground.ExecutablePath))
        {
            var byPath = enabled.FirstOrDefault(r =>
                string.Equals(r.ExecutablePath, foreground.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            if (byPath is not null) return byPath;
        }

        string fileName = foreground.FileName;
        return string.IsNullOrEmpty(fileName)
            ? null
            : enabled.FirstOrDefault(r => string.Equals(r.FileName, fileName, StringComparison.OrdinalIgnoreCase));
    }
}
