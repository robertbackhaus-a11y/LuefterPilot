using LuefterPilot.Core.Config;
using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Models;
using Xunit;

namespace LuefterPilot.Tests;

public class ConfigTests
{
    private static AppConfig LoadJson(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"lp-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, json);
            return ConfigStore.Load(path)!;
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".defekt");
        }
    }

    [Fact]
    public void Null_lists_do_not_crash()
    {
        var c = LoadJson("""{ "Curves": null, "Fans": [null], "Alarms": null, "OverviewSensors": null }""");
        Assert.Empty(c.Curves);
        Assert.Empty(c.Fans);
        Assert.Empty(c.Alarms);
        Assert.NotNull(c.OverviewSensors);
    }

    [Fact]
    public void Out_of_range_values_are_clamped()
    {
        var c = LoadJson("""
        {
          "UpdateIntervalMs": 0,
          "SensorHoldSeconds": 1e12,
          "Curves": [ { "Id": "c", "Points": null, "Hysteresis": -5, "FixedPercent": 500 } ],
          "Fans": [ { "ControlId": "ctl", "MinPercent": -10, "MaxPercent": 900, "StepUpPerSecond": -1 } ],
          "Alarms": [ { "SensorId": "s", "DelaySeconds": 1e9 } ]
        }
        """);
        Assert.Equal(250, c.UpdateIntervalMs);
        Assert.Equal(ConfigStore.MaxSensorHoldSeconds, c.SensorHoldSeconds);
        Assert.Empty(c.Curves[0].Points);
        Assert.Equal(0, c.Curves[0].Hysteresis);
        Assert.Equal(100, c.Curves[0].FixedPercent);
        Assert.Equal(0, c.Fans[0].MinPercent);
        Assert.Equal(100, c.Fans[0].MaxPercent);
        Assert.Equal(0, c.Fans[0].StepUpPerSecond);
        Assert.Equal(ConfigStore.MaxAlarmDelaySeconds, c.Alarms[0].DelaySeconds);
    }

    [Fact]
    public void Huge_hold_time_cannot_disable_failsafe()
    {
        // Auch ohne Laden über ConfigStore (z. B. Wert direkt gesetzt) greift die Obergrenze.
        var hw = new FakeBackend();
        hw.Values["t"] = 50;
        var cfg = new AppConfig
        {
            SensorHoldSeconds = 1e9,
            Curves = { new CurveConfig { Id = "c", SensorId = "t", Hysteresis = 0, Points = new() { new(30, 30), new(70, 70) } } },
            Fans = { new FanConfig { ControlId = "ctl", Enabled = true, CurveId = "c" } },
        };
        var engine = new FanEngine(hw, cfg);
        engine.Tick(TimeSpan.FromSeconds(1));
        hw.Values["t"] = null;
        for (int i = 0; i < ConfigStore.MaxSensorHoldSeconds + 2; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.GetState("ctl").Failsafe);
        Assert.Equal(100, hw.Set["ctl"], 3);
    }
}
