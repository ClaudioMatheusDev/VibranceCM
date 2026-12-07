using VibranceCM.Core.Gpu;

namespace VibranceCM.Tests;

public class VibranceRangeTests
{
    private static readonly VibranceRange Nvidia = new(0, 0, 63);
    private static readonly VibranceRange Amd = new(0, 100, 200);

    [Theory]
    [InlineData(50, 0)]
    [InlineData(100, 63)]
    [InlineData(75, 32)]
    [InlineData(0, 0)]   // NVIDIA não desce abaixo do padrão
    [InlineData(150, 63)] // limita em 100%
    public void Nvidia_percent_to_raw(int percent, int raw) => Assert.Equal(raw, Nvidia.ToRaw(percent));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(25, 50)]
    [InlineData(50, 100)]
    [InlineData(100, 200)]
    public void Amd_percent_to_raw(int percent, int raw) => Assert.Equal(raw, Amd.ToRaw(percent));

    [Theory]
    [InlineData(0, 50)]
    [InlineData(63, 100)]
    public void Nvidia_raw_to_percent(int raw, int percent) => Assert.Equal(percent, Nvidia.ToPercent(raw));

    [Fact]
    public void Amd_roundtrip_is_exact()
    {
        for (int p = 0; p <= 100; p++) Assert.Equal(p, Amd.ToPercent(Amd.ToRaw(p)));
    }

    [Fact]
    public void Min_percent_reflects_hardware()
    {
        Assert.Equal(50, Nvidia.MinPercent);
        Assert.Equal(0, Amd.MinPercent);
    }
}
