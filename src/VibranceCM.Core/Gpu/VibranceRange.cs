namespace VibranceCM.Core.Gpu;

/// <summary>
/// Faixa de valores "crus" que o driver aceita para um monitor.
/// O app trabalha sempre com uma porcentagem neutra de fabricante (0–100),
/// onde 50% = padrão do driver e 100% = máximo, igual ao painel da NVIDIA.
/// </summary>
public readonly record struct VibranceRange(int Min, int Default, int Max)
{
    public const int DefaultPercent = 50;

    public int ToRaw(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        double raw = percent <= DefaultPercent
            ? Min + (Default - Min) * (percent / 50.0)
            : Default + (Max - Default) * ((percent - DefaultPercent) / 50.0);
        return Math.Clamp((int)Math.Round(raw), Min, Max);
    }

    public int ToPercent(int raw)
    {
        raw = Math.Clamp(raw, Min, Max);
        if (raw == Default) return DefaultPercent;
        double pct = raw < Default
            ? 50.0 * (raw - Min) / (Default - Min)
            : DefaultPercent + 50.0 * (raw - Default) / (Max - Default);
        return Math.Clamp((int)Math.Round(pct), 0, 100);
    }

    /// <summary>Menor porcentagem que o hardware representa (a NVIDIA não desce de 50%).</summary>
    public int MinPercent => Default == Min ? DefaultPercent : 0;
}
