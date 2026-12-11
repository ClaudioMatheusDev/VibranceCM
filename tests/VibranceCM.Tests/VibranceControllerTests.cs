using VibranceCM.Core;
using VibranceCM.Core.Gpu;
using VibranceCM.Core.Monitoring;
using VibranceCM.Core.Settings;

namespace VibranceCM.Tests;

public class VibranceControllerTests
{
    private const string D1 = @"\\.\DISPLAY1";
    private const string D2 = @"\\.\DISPLAY2";
    private const string GamePath = @"C:\Games\cs2\cs2.exe";
    private const string GameExe = "cs2.exe";

    private static (FakeVibranceProvider gpu, VibranceController controller, AppSettings settings) Create()
    {
        var gpu = new FakeVibranceProvider(new VibranceRange(0, 100, 200), D1, D2);
        var settings = new AppSettings
        {
            WindowsLevel = 50,
            Rules = { new AppRule { Name = "CS2", ExecutablePath = GamePath, Level = 100 } },
        };
        return (gpu, new VibranceController(gpu, settings), settings);
    }

    [Fact]
    public void Game_in_foreground_applies_its_level_to_all_monitors()
    {
        var (gpu, controller, _) = Create();
        controller.OnForegroundChanged(new ForegroundInfo(1, GameExe, D1));

        Assert.Equal(200, gpu.Levels[D1]);
        Assert.Equal(200, gpu.Levels[D2]);
        Assert.Equal("CS2", controller.ActiveRule?.Name);
    }

    [Fact]
    public void Leaving_the_game_restores_windows_level()
    {
        var (gpu, controller, _) = Create();
        controller.OnForegroundChanged(new ForegroundInfo(1, GameExe, D1));
        controller.OnForegroundChanged(new ForegroundInfo(2, "explorer.exe", D1));

        Assert.Equal(100, gpu.Levels[D1]);
        Assert.Null(controller.ActiveRule);
    }

    [Fact]
    public void Only_game_monitor_leaves_other_monitors_at_windows_level()
    {
        var (gpu, controller, settings) = Create();
        settings.OnlyGameMonitor = true;
        controller.OnForegroundChanged(new ForegroundInfo(1, GameExe, D2));

        Assert.Equal(100, gpu.Levels[D1]);
        Assert.Equal(200, gpu.Levels[D2]);
    }

    [Fact]
    public void Does_not_write_to_driver_when_value_already_matches()
    {
        var (gpu, controller, _) = Create();
        var game = new ForegroundInfo(1, GameExe, D1);
        controller.OnForegroundChanged(game);
        int calls = gpu.SetCalls;

        controller.OnForegroundChanged(game);
        Assert.Equal(calls, gpu.SetCalls);
    }

    [Fact]
    public void Reapplies_when_driver_resets_the_value()
    {
        var (gpu, controller, _) = Create();
        var game = new ForegroundInfo(1, GameExe, D1);
        controller.OnForegroundChanged(game);

        gpu.Levels[D1] = 100; // driver resetou
        controller.Reevaluate();
        Assert.Equal(200, gpu.Levels[D1]);
    }

    [Fact]
    public void Pause_applies_windows_level_and_ignores_rules()
    {
        var (gpu, controller, _) = Create();
        controller.OnForegroundChanged(new ForegroundInfo(1, GameExe, D1));
        controller.SetPaused(true);

        Assert.Equal(100, gpu.Levels[D1]);
        Assert.Null(controller.ActiveRule);
    }

    [Fact]
    public void Gpu_errors_are_reported_instead_of_thrown()
    {
        var gpu = new ThrowingProvider();
        var controller = new VibranceController(gpu, new AppSettings());
        string? error = null;
        controller.Error += (_, message) => error = message;

        controller.Reevaluate();
        Assert.Equal("falhou", error);
    }

    private sealed class ThrowingProvider : IVibranceProvider
    {
        public string VendorName => "Fake";
        public IReadOnlyList<GpuDisplay> Displays { get; } = new[] { new GpuDisplay(D1, D1, new VibranceRange(0, 0, 63)) };
        public int GetRawLevel(GpuDisplay display) => throw new GpuException("falhou");
        public void SetRawLevel(GpuDisplay display, int rawLevel) => throw new GpuException("falhou");
        public void Dispose() { }
    }

    [Fact]
    public void Driver_error_is_reported_once_and_recovery_is_signaled()
    {
        var (gpu, controller, _) = Create();
        var errors = new List<string>();
        int recovered = 0;
        controller.Error += (_, message) => errors.Add(message);
        controller.Recovered += (_, _) => recovered++;

        gpu.Fail = true;
        controller.Reevaluate();
        controller.Reevaluate();
        controller.Reevaluate();

        Assert.Equal(2, errors.Count); // um por monitor, não um por checagem
        Assert.True(controller.HasVibranceErrors);

        gpu.Fail = false;
        controller.Reevaluate();

        Assert.Equal(1, recovered);
        Assert.False(controller.HasVibranceErrors);
    }

    [Fact]
    public void Replacing_the_provider_applies_the_current_state_to_the_new_monitors()
    {
        var (_, controller, _) = Create();
        controller.OnForegroundChanged(new ForegroundInfo(1, GameExe, D1));

        var newGpu = new FakeVibranceProvider(new VibranceRange(0, 100, 200), D1, D2, @"\\.\DISPLAY3");
        controller.ReplaceProvider(newGpu);

        Assert.All(newGpu.Levels.Values, level => Assert.Equal(200, level));
        Assert.Same(newGpu, controller.Provider);
    }
}
