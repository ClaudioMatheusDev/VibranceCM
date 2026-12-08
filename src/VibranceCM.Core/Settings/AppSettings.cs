using System.Text.Json.Serialization;
using VibranceCM.Core.Display;

namespace VibranceCM.Core.Settings;

/// <summary>Regra de vibrância para um programa (normalmente um jogo).</summary>
public sealed class AppRule
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Caminho completo do .exe.</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>Vibrância em porcentagem (50 = padrão do driver, 100 = máximo).</summary>
    public int Level { get; set; } = 80;

    public bool Enabled { get; set; } = true;

    /// <summary>Resolução a usar no monitor do jogo enquanto ele estiver na frente; null = não mexer.</summary>
    public DisplayMode? Resolution { get; set; }

    [JsonIgnore] // calculado a partir do caminho; não precisa ir para o settings.json
    public string FileName => Path.GetFileName(ExecutablePath);
}

public sealed class AppSettings
{
    /// <summary>Vibrância usada no Windows e em programas sem regra.</summary>
    public int WindowsLevel { get; set; } = 50;

    /// <summary>Se verdadeiro, só o monitor onde o jogo está recebe a vibrância do jogo.</summary>
    public bool OnlyGameMonitor { get; set; }

    /// <summary>Iniciar minimizado na bandeja.</summary>
    public bool StartMinimized { get; set; } = true;

    public List<AppRule> Rules { get; set; } = new();
}
