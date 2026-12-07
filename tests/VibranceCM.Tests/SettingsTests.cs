using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "VibranceCM.Tests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var settings = new SettingsStore(SettingsPath).Load();
        Assert.Equal(50, settings.WindowsLevel);
        Assert.Empty(settings.Rules);
    }

    [Fact]
    public void Save_and_load_roundtrip()
    {
        var store = new SettingsStore(SettingsPath);
        store.Save(new AppSettings
        {
            WindowsLevel = 60,
            OnlyGameMonitor = true,
            Rules = { new AppRule { Name = "Valorant", ExecutablePath = @"C:\Riot\VALORANT.exe", Level = 90, Enabled = false } },
        });

        var loaded = store.Load();
        Assert.Equal(60, loaded.WindowsLevel);
        Assert.True(loaded.OnlyGameMonitor);
        var rule = Assert.Single(loaded.Rules);
        Assert.Equal("Valorant", rule.Name);
        Assert.Equal(90, rule.Level);
        Assert.False(rule.Enabled);
    }

    [Fact]
    public void Corrupt_file_is_backed_up_and_defaults_are_used()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, "{ isto não é json");

        var settings = new SettingsStore(SettingsPath).Load();
        Assert.Empty(settings.Rules);
        Assert.True(File.Exists(SettingsPath + ".bak"));
    }

    [Fact]
    public void Matcher_prefers_full_path_then_file_name()
    {
        var exact = new AppRule { Name = "A", ExecutablePath = @"C:\Steam\game.exe" };
        var other = new AppRule { Name = "B", ExecutablePath = @"D:\Old\game.exe" };
        var rules = new[] { other, exact };

        Assert.Same(exact, RuleMatcher.Find(rules, new ForegroundInfo(1, @"c:\steam\GAME.exe", null)));
        // Caminho não bate (jogo mudou de pasta ou processo protegido): casa pelo nome do .exe.
        Assert.Same(other, RuleMatcher.Find(rules, new ForegroundInfo(1, "game.exe", null)));
    }

    [Fact]
    public void Matcher_ignores_disabled_rules()
    {
        var rules = new[] { new AppRule { ExecutablePath = @"C:\g.exe", Enabled = false } };
        Assert.Null(RuleMatcher.Find(rules, new ForegroundInfo(1, @"C:\g.exe", null)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
