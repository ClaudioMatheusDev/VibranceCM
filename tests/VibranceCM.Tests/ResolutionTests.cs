using VibranceCM.Core;
using VibranceCM.Core.Display;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM.Tests;

public class ResolutionTests
{
    private const string D1 = @"\\.\DISPLAY1";
    private const string D2 = @"\\.\DISPLAY2";
    private static readonly DisplayMode Native = new(1920, 1080, 144);
    private static readonly DisplayMode Stretched = new(1280, 960, 144);

    private sealed class FakeDisplayModes : IDisplayModeService
    {
        public Dictionary<string, DisplayMode> Current { get; } = new(StringComparer.OrdinalIgnoreCase)
        {
            [D1] = Native,
            [D2] = Native,
        };

        public HashSet<DisplayMode> Rejected { get; } = new();
        public int SetCalls { get; private set; }
        public List<string> Restored { get; } = new();

        public DisplayMode? GetCurrent(string deviceName) => Current.GetValueOrDefault(deviceName);

        public IReadOnlyList<DisplayMode> GetSupportedModes(string deviceName) => new[] { Native, Stretched };

        public bool TrySet(string deviceName, DisplayMode mode, out string? error)
        {
            SetCalls++;
            if (Rejected.Contains(mode))
            {
                error = "recusado";
                return false;
            }
            Current[deviceName] = mode;
            error = null;
            return true;
        }

        public void Restore(string deviceName)
        {
            Restored.Add(deviceName);
            Current[deviceName] = Native;
        }
    }

    private static (FakeDisplayModes modes, VibranceController controller) Create(DisplayMode? resolution = null)
    {
        var settings = new AppSettings
        {
            Rules = { new AppRule { Name = "CS2", ExecutablePath = "cs2.exe", Level = 80, Resolution = resolution ?? Stretched } },
        };
        var modes = new FakeDisplayModes();
        // Sem GPU NVIDIA/AMD: a resolução precisa funcionar mesmo assim.
        return (modes, new VibranceController(null, settings, modes));
    }

    private static ForegroundInfo Game(string monitor = D1) => new(1, "cs2.exe", monitor);
    private static ForegroundInfo Desktop => new(2, "explorer.exe", D1);

    [Fact]
    public void Game_changes_resolution_only_on_its_monitor()
    {
        var (modes, controller) = Create();
        controller.OnForegroundChanged(Game(D2));

        Assert.Equal(Native, modes.Current[D1]);
        Assert.Equal(Stretched, modes.Current[D2]);
    }

    [Fact]
    public void Leaving_the_game_restores_resolution()
    {
        var (modes, controller) = Create();
        controller.OnForegroundChanged(Game());
        controller.OnForegroundChanged(Desktop);

        Assert.Equal(new[] { D1 }, modes.Restored);
        Assert.Equal(Native, modes.Current[D1]);
    }

    [Fact]
    public void Polling_does_not_change_the_mode_again()
    {
        var (modes, controller) = Create();
        controller.OnForegroundChanged(Game());
        controller.OnForegroundChanged(Game());
        controller.Reevaluate();

        Assert.Equal(1, modes.SetCalls);
    }

    [Fact]
    public void Nothing_is_restored_if_the_mode_was_already_right()
    {
        var (modes, controller) = Create(resolution: Native);
        controller.OnForegroundChanged(Game());
        controller.OnForegroundChanged(Desktop);

        Assert.Equal(0, modes.SetCalls);
        Assert.Empty(modes.Restored);
    }

    [Fact]
    public void Moving_the_game_to_another_monitor_restores_the_first()
    {
        var (modes, controller) = Create();
        controller.OnForegroundChanged(Game(D1));
        controller.OnForegroundChanged(Game(D2));

        Assert.Equal(Native, modes.Current[D1]);
        Assert.Equal(Stretched, modes.Current[D2]);
    }

    [Fact]
    public void Rejected_mode_is_reported_once_and_not_retried_while_in_game()
    {
        var (modes, controller) = Create();
        modes.Rejected.Add(Stretched);
        var errors = new List<string>();
        controller.Error += (_, e) => errors.Add(e);

        controller.OnForegroundChanged(Game());
        controller.Reevaluate();
        controller.Reevaluate();

        Assert.Equal(1, modes.SetCalls);
        Assert.Single(errors);

        // Saindo e voltando ao jogo, tenta de novo.
        controller.OnForegroundChanged(Desktop);
        controller.OnForegroundChanged(Game());
        Assert.Equal(2, modes.SetCalls);
    }

    [Fact]
    public void Pause_and_exit_restore_resolution()
    {
        var (modes, controller) = Create();
        controller.OnForegroundChanged(Game());
        controller.SetPaused(true);
        Assert.Equal(Native, modes.Current[D1]);

        controller.SetPaused(false);
        Assert.Equal(Stretched, modes.Current[D1]);
        controller.RestoreAll();
        Assert.Equal(Native, modes.Current[D1]);
    }

    [Fact]
    public void Display_mode_matching_treats_zero_frequency_as_any()
    {
        Assert.True(new DisplayMode(1280, 960, 0).IsSatisfiedBy(new DisplayMode(1280, 960, 240)));
        Assert.False(new DisplayMode(1280, 960, 144).IsSatisfiedBy(new DisplayMode(1280, 960, 240)));
        Assert.Equal("1280 × 960 @ 144 Hz", Stretched.ToString());
    }
}
