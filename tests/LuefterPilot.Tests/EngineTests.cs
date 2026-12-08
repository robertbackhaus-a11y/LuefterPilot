using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Models;
using Xunit;

namespace LuefterPilot.Tests;

public class EngineTests
{
    private static (FakeBackend hw, FanEngine engine, FanConfig fan) Setup(float temp = 50)
    {
        var hw = new FakeBackend();
        hw.Values["t"] = temp;
        var fan = new FanConfig
        {
            ControlId = "ctl", Enabled = true, CurveId = "c",
            MinPercent = 20, StartPercent = 35, StepUpPerSecond = 10, StepDownPerSecond = 5,
        };
        var cfg = new AppConfig
        {
            Curves = { new CurveConfig { Id = "c", SensorId = "t", Hysteresis = 0,
                Points = new() { new(30, 0), new(50, 40), new(70, 100) } } },
            Fans = { fan },
        };
        return (hw, new FanEngine(hw, cfg), fan);
    }

    [Fact]
    public void Ramps_toward_target()
    {
        var (hw, engine, _) = Setup(50);
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(40, hw.Set["ctl"], 3);

        hw.Values["t"] = 70; // Ziel 100, max +10/s
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(50, hw.Set["ctl"], 3);

        hw.Values["t"] = 30; // Ziel = Min 20, max -5/s
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(45, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Missing_sensor_goes_to_100_immediately()
    {
        var (hw, engine, _) = Setup(50);
        engine.Tick(TimeSpan.FromSeconds(1));
        hw.Values["t"] = null;
        engine.Tick(TimeSpan.FromSeconds(1)); // kurzer Aussetzer: letzter Wert wird gehalten
        Assert.Equal(40, hw.Set["ctl"], 3);
        Assert.False(engine.GetState("ctl").Failsafe);
        for (int i = 0; i < 10; i++) engine.Tick(TimeSpan.FromSeconds(1)); // > 10 s weg
        Assert.Equal(100, hw.Set["ctl"], 3);
        Assert.True(engine.GetState("ctl").Failsafe);
    }

    [Fact]
    public void Min_percent_prevents_stop_unless_allowed()
    {
        var (hw, engine, fan) = Setup(20);
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(20, hw.Set["ctl"], 3);

        fan.AllowStop = true;
        for (int i = 0; i < 10; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(0, hw.Set["ctl"], 3);

        hw.Values["t"] = 35; // Ziel 10 %, Anlaufhilfe → 35 %
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(35, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Disabling_or_pausing_returns_fan_to_bios()
    {
        var (hw, engine, fan) = Setup(50);
        engine.Tick(TimeSpan.FromSeconds(1));
        fan.Enabled = false;
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Contains("ctl", hw.ResetCalls);
        Assert.Null(engine.GetState("ctl").Output);

        fan.Enabled = true;
        engine.Tick(TimeSpan.FromSeconds(1));
        engine.SetPaused(true);
        Assert.False(hw.Set.ContainsKey("ctl"));
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(hw.Set.ContainsKey("ctl"));
    }

    [Fact]
    public void Alarm_forces_100_and_releases_afterwards()
    {
        var (hw, engine, _) = Setup(50);
        hw.Values["flow"] = 80;
        engine.Config.Alarms.Add(new AlarmRule { SensorId = "flow", Above = false, Threshold = 20, DelaySeconds = 0 });
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(40, hw.Set["ctl"], 3);
        Assert.False(engine.AlarmActive);

        hw.Values["flow"] = 5;
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(100, hw.Set["ctl"], 3);
        Assert.True(engine.AlarmActive);

        hw.Values["flow"] = null; // Sensor weg → letzter Wert (5) gehalten, Alarm bleibt
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.AlarmActive);

        hw.Values["flow"] = 80; // zurück, Rampe nach unten (-5 %/s)
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(engine.AlarmActive);
        Assert.Equal(95, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Short_dropouts_and_spikes_do_not_trigger_alarm()
    {
        var (hw, engine, _) = Setup(50);
        hw.Values["water"] = 30;
        hw.Values["flow"] = 80;
        engine.Config.Alarms.Add(new AlarmRule { SensorId = "water", Above = true, Threshold = 42 });
        engine.Config.Alarms.Add(new AlarmRule { SensorId = "flow", Above = false, Threshold = 20 });
        engine.Tick(TimeSpan.FromSeconds(1));

        // USB-Sensor liefert alle paar Sekunden kurz nichts / NaN / 0
        for (int i = 0; i < 30; i++)
        {
            hw.Values["water"] = i % 3 == 0 ? null : i % 3 == 1 ? float.NaN : 30;
            hw.Values["flow"] = i % 4 == 0 ? 0 : 80;
            engine.Tick(TimeSpan.FromSeconds(1));
            Assert.False(engine.AlarmActive, engine.AlarmText);
        }

        // Dauerhaft zu wenig Durchfluss → Alarm nach 5 s
        hw.Values["flow"] = 3;
        for (int i = 0; i < 5; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(engine.AlarmActive);
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.True(engine.AlarmActive);
        Assert.Equal(100, hw.Set["ctl"], 3);
    }

    [Fact]
    public void Manual_mode_uses_percent_and_respects_limits()
    {
        var (hw, engine, fan) = Setup(50);
        fan.Mode = FanMode.Manual;
        fan.CurveId = null;
        fan.ManualPercent = 65;
        fan.StepUpPerSecond = 0;
        fan.StepDownPerSecond = 0;
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(65, hw.Set["ctl"], 3);

        fan.MinPercent = 60;
        fan.ManualPercent = 10; // Minimum greift (z. B. Pumpe)
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(60, hw.Set["ctl"], 3);

        hw.Values["t"] = null; // Sensoren egal im manuellen Modus
        for (int i = 0; i < 15; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(60, hw.Set["ctl"], 3);
        Assert.False(engine.GetState("ctl").Failsafe);
    }

    [Fact]
    public void Test_spins_uncontrolled_fan_briefly_then_returns_to_bios()
    {
        var (hw, engine, fan) = Setup(50);
        fan.Enabled = false;
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(hw.Set.ContainsKey("ctl"));

        engine.StartTest("ctl", 3);
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(100, hw.Set["ctl"], 3);
        Assert.True(engine.GetState("ctl").Testing);

        for (int i = 0; i < 3; i++) engine.Tick(TimeSpan.FromSeconds(1));
        Assert.False(hw.Set.ContainsKey("ctl"));
        Assert.Contains("ctl", hw.ResetCalls);
    }
}
