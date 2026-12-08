namespace VibranceCM.Core.Display;

/// <summary>Modo de vídeo de um monitor.</summary>
/// <param name="Frequency">Taxa de atualização em Hz; 0 = manter a atual.</param>
public sealed record DisplayMode(int Width, int Height, int Frequency)
{
    /// <summary>Verdadeiro se <paramref name="current"/> já atende este modo.</summary>
    public bool IsSatisfiedBy(DisplayMode current) =>
        current.Width == Width && current.Height == Height && (Frequency == 0 || current.Frequency == Frequency);

    public override string ToString() => Frequency > 0 ? $"{Width} × {Height} @ {Frequency} Hz" : $"{Width} × {Height}";
}

/// <summary>Lê, troca e restaura a resolução dos monitores.</summary>
public interface IDisplayModeService
{
    DisplayMode? GetCurrent(string deviceName);

    IReadOnlyList<DisplayMode> GetSupportedModes(string deviceName);

    /// <summary>Troca temporariamente o modo (não grava no registro do Windows).</summary>
    bool TrySet(string deviceName, DisplayMode mode, out string? error);

    /// <summary>Volta ao modo salvo nas configurações de vídeo do Windows.</summary>
    void Restore(string deviceName);
}
