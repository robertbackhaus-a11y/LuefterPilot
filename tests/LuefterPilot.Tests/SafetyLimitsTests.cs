using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.Models;
using Xunit;

namespace LuefterPilot.Tests;

public class SafetyLimitsTests
{
    private static (FakeBackend hw, FanEngine engine, FanConfig fan) Setup()
    {
        var hw = new FakeBackend
        {
            Sensors = new List<SensorInfo>
            {
                new("cpu", "CPU Package", "Intel Core i9-13900K", SensorKind.Temperature, "Cpu"),
                new("gpu", "GPU Core", "NVIDIA GeForce RTX 5090", SensorKind.Temperature, "GpuNvidia"),
                new("hot", "GPU Memory Junction", "NVIDIA GeForce RTX 5090", SensorKind.Temperature, "GpuNvidia"),
                new("water", "Water Temperature", "high flow NEXT", SensorKind.Temperature, "Cooler"),
            },
        };
        hw.Values["cpu"] = 60;
        hw.Values["gpu"] = 50;
        hw.Values["hot"] = 70;
        hw.Values["water"] = 32;
        // Absichtlich leise eingestellt: fester Wert 20 %, Lüfterstopp erlaubt, keine Not-Aus-Regeln
        var fan = new FanConfig
        {
            ControlId = "ctl", Enabled = true, Mode = FanMode.Manual, ManualPercent = 20,
            MinPercent = 0, AllowStop = true, StepUpPerSecond = 0, StepDownPerSecond = 0,
        };
        var engine = new FanEngine(hw, new AppConfig { Fans = { fan } });
        return (hw, engine, fan);
    }

    [Theory]
    [InlineData("cpu", 99f)]
    [InlineData("gpu", 91f)]
    [InlineData("water", 51f)]
    public void Overheating_forces_100_after_delay_regardless_of_config(string sensor, float value)
    {
        var (hw, engine, _) = Setup();
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(20, hw.Set["ctl"], 3);

        hw.Values[sensor] = value;
        for (int i = 0; i < SafetyLimits.DelaySeconds; i++)
        {
            engine.Tick(TimeSpan.FromSeconds(1));
            Assert.False(engine.EmergencyActive);
        }
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.EmergencyActive);
        Assert.Equal(100, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Releases_only_with_margin_below_limit()
    {
        var (hw, engine, _) = Setup();
        hw.Values["water"] = 52;
        for (int i = 0; i < 7; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.EmergencyActive);

        hw.Values["water"] = 47; // unter der Grenze, aber noch nicht weit genug
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.EmergencyActive);
        Assert.Equal(100, hw.Set["ctl"], 3);

        hw.Values["water"] = 44;
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(engine.EmergencyActive);
        Assert.Equal(20, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Short_spikes_implausible_values_and_hot_spots_are_ignored()
    {
        var (hw, engine, _) = Setup();
        hw.Values["hot"] = 105;   // Speicher-Junction zählt nicht
        hw.Values["gpu"] = 255;   // Lesefehler
        for (int i = 0; i < 10; i++)
        {
            hw.Values["cpu"] = i % 3 == 0 ? 100 : 70; // kurze Boost-Spitzen
            engine.Tick(TimeSpan.FromSeconds(1));
            Assert.False(engine.EmergencyActive, engine.EmergencyText);
        }
    }

    [Fact]
    public void Pause_still_hands_fans_to_bios()
    {
        var (hw, engine, _) = Setup();
        hw.Values["cpu"] = 99;
        engine.SetPaused(true);
        for (int i = 0; i < 7; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(hw.Set.ContainsKey("ctl"));
    }
}
