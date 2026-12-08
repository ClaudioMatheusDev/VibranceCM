using VibranceCM.Core.Monitoring;

namespace VibranceCM.Core.Settings;

public static class RuleMatcher
{
    /// <summary>
    /// Procura a regra do programa em primeiro plano pelo nome do .exe.
    /// O caminho completo não é usado de propósito: lê-lo exigiria abrir o processo do jogo,
    /// e é melhor não encostar em processos protegidos por anti-cheat.
    /// </summary>
    public static AppRule? Find(IEnumerable<AppRule> rules, ForegroundInfo? foreground)
    {
        if (foreground is null || string.IsNullOrEmpty(foreground.ExecutableName)) return null;

        string wanted = ProcessNames.Normalize(foreground.ExecutableName);
        return rules.FirstOrDefault(r =>
            r.Enabled &&
            !string.IsNullOrWhiteSpace(r.ExecutablePath) &&
            string.Equals(ProcessNames.Normalize(r.FileName), wanted, StringComparison.OrdinalIgnoreCase));
    }
}
