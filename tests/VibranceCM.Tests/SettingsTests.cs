using VibranceCM.Core.Display;
using VibranceCM.Core.Gpu;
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
    public void Matcher_uses_only_the_executable_name_ignoring_case()
    {
        var rule = new AppRule { Name = "A", ExecutablePath = @"C:\Steam\game.exe" };
        Assert.Same(rule, RuleMatcher.Find(new[] { rule }, new ForegroundInfo(1, "GAME.exe", null)));
        Assert.Null(RuleMatcher.Find(new[] { rule }, new ForegroundInfo(1, "other.exe", null)));
    }

    [Fact]
    public void Matcher_accepts_rules_saved_with_only_the_name()
    {
        // Jogos protegidos adicionados pela lista de programas abertos ficam só com o nome.
        var rule = new AppRule { ExecutablePath = "VALORANT-Win64-Shipping.exe" };
        Assert.Same(rule, RuleMatcher.Find(new[] { rule }, new ForegroundInfo(1, "valorant-win64-shipping.exe", null)));
    }

    [Fact]
    public void Matcher_handles_executables_without_exe_extension()
    {
        // A lista de processos do Windows dá "soffice.bin" e o watcher acrescenta ".exe".
        var rule = new AppRule { ExecutablePath = @"C:\LibreOffice\program\soffice.bin" };
        Assert.Same(rule, RuleMatcher.Find(new[] { rule }, new ForegroundInfo(1, "soffice.bin.exe", null)));
    }

    [Fact]
    public void Matcher_ignores_disabled_rules()
    {
        var rules = new[] { new AppRule { ExecutablePath = @"C:\g.exe", Enabled = false } };
        Assert.Null(RuleMatcher.Find(rules, new ForegroundInfo(1, "g.exe", null)));
    }

    [Fact]
    public void Resolution_survives_save_and_load()
    {
        var store = new SettingsStore(SettingsPath);
        store.Save(new AppSettings
        {
            Rules =
            {
                new AppRule { ExecutablePath = "cs2.exe", Resolution = new DisplayMode(1280, 960, 144) },
                new AppRule { ExecutablePath = "other.exe" },
            },
        });

        var loaded = store.Load();
        Assert.Equal(new DisplayMode(1280, 960, 144), loaded.Rules[0].Resolution);
        Assert.Null(loaded.Rules[1].Resolution);
    }

    [Fact]
    public void Driver_conflict_warning_only_when_both_are_installed()
    {
        Assert.Null(VibranceProviderFactory.BuildDriverConflictWarning(true, false, "NVIDIA"));
        Assert.Null(VibranceProviderFactory.BuildDriverConflictWarning(false, true, "AMD"));
        Assert.Null(VibranceProviderFactory.BuildDriverConflictWarning(false, false, null));

        string? warning = VibranceProviderFactory.BuildDriverConflictWarning(true, true, "NVIDIA");
        Assert.NotNull(warning);
        Assert.Contains("Usando: NVIDIA", warning);
        Assert.Contains("Nenhum dos dois", VibranceProviderFactory.BuildDriverConflictWarning(true, true, null));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
