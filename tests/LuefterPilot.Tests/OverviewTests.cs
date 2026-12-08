using LuefterPilot.Core.Config;
using LuefterPilot.Core.Engine;
using LuefterPilot.Core.Hardware;
using LuefterPilot.Core.History;
using LuefterPilot.Core.Models;
using LuefterPilot.Core.Overview;
using Xunit;

namespace LuefterPilot.Tests;

public class OverviewTests
{
    // Sensoren wie im LuefterProbe-Bericht (ROG MAXIMUS Z790 HERO BTF, RTX 5090, high flow NEXT)
    private static FakeBackend Z790()
    {
        const string hf = "/usbhid/0C70/F012/24375-33921";
        return new FakeBackend
        {
            Sensors = new List<SensorInfo>
            {
                new("/lpc/nct6798d/0/temperature/0", "CPU Core", "Nuvoton NCT6798D", SensorKind.Temperature, "SuperIO"),
                new("/intelcpu/0/temperature/0", "Core Max", "13th Gen Intel Core i9-13900K", SensorKind.Temperature, "Cpu"),
                new("/intelcpu/0/temperature/26", "CPU Package", "13th Gen Intel Core i9-13900K", SensorKind.Temperature, "Cpu"),
                new("/gpu-nvidia/0/temperature/0", "GPU Core", "NVIDIA GeForce RTX 5090", SensorKind.Temperature, "GpuNvidia"),
                new("/gpu-nvidia/0/temperature/3", "GPU Memory Junction", "NVIDIA GeForce RTX 5090", SensorKind.Temperature, "GpuNvidia"),
                new(hf + "/flow/0", "Flow", "high flow NEXT", SensorKind.Flow, "Cooler"),
                new(hf + "/level/0", "Water Quality", "high flow NEXT", SensorKind.Level, "Cooler"),
                new(hf + "/temperature/0", "Water Temperature", "high flow NEXT", SensorKind.Temperature, "Cooler"),
                new(hf + "/temperature/1", "External Temperature", "high flow NEXT", SensorKind.Temperature, "Cooler"),
            },
        };
    }

    [Fact]
    public void Picks_sensors_of_the_probe_report()
    {
        var hw = Z790();
        Assert.Equal("/usbhid/0C70/F012/24375-33921/flow/0", OverviewSlots.PickDefault(OverviewSlots.Flow, hw));
        Assert.Equal("/usbhid/0C70/F012/24375-33921/temperature/0", OverviewSlots.PickDefault(OverviewSlots.WaterTemperature, hw));
        Assert.Equal("/usbhid/0C70/F012/24375-33921/level/0", OverviewSlots.PickDefault(OverviewSlots.WaterQuality, hw));
        Assert.Equal("/intelcpu/0/temperature/0", OverviewSlots.PickDefault(OverviewSlots.CpuCore, hw));
        // RTX 5090 hat keinen Hot Spot → GPU Core als Ersatz
        Assert.Equal("/gpu-nvidia/0/temperature/0", OverviewSlots.PickDefault(OverviewSlots.GpuHotSpot, hw));
    }

    [Fact]
    public void Prefers_gpu_hot_spot_when_present()
    {
        var hw = Z790();
        hw.Sensors = hw.Sensors.Append(new SensorInfo("/gpu-amd/0/temperature/2", "GPU Hot Spot", "Radeon", SensorKind.Temperature, "GpuAmd")).ToList();
        Assert.Equal("/gpu-amd/0/temperature/2", OverviewSlots.PickDefault(OverviewSlots.GpuHotSpot, hw));
    }

    [Fact]
    public void Merge_fills_overview_but_keeps_user_choice()
    {
        var hw = Z790();
        var cfg = new AppConfig { OverviewSensors = { [OverviewSlots.CpuCore] = "/intelcpu/0/temperature/26" } };
        ConfigStore.Merge(cfg, hw);
        Assert.Equal("/intelcpu/0/temperature/26", cfg.OverviewSensors[OverviewSlots.CpuCore]);
        Assert.Equal(OverviewSlots.All.Count, cfg.OverviewSensors.Count);
    }

    [Fact]
    public void History_trims_spacing_and_age()
    {
        var h = new HistorySeries(TimeSpan.FromMinutes(10), TimeSpan.FromMilliseconds(900));
        var t0 = new DateTime(2026, 12, 7, 12, 0, 0);
        h.Add(t0, 30);
        h.Add(t0.AddMilliseconds(250), 31); // zu dicht, verworfen
        Assert.Equal(1, h.Count);
        for (var i = 1; i <= 1200; i++) h.Add(t0.AddSeconds(i), i % 2 == 0 ? 40 : null);
        Assert.Equal(t0.AddSeconds(600), h[0].Time); // ältere als 10 min weg
        var stats = h.Stats(t0.AddSeconds(1100))!.Value;
        Assert.Equal(40, stats.Min);
        Assert.Equal(40, stats.Max);
        Assert.Equal(51, stats.Count); // gerade Sekunden 1100..1200
        Assert.Null(h.Stats(t0.AddSeconds(1300)));
        h.Add(t0.AddSeconds(1201), float.NaN);
        Assert.Null(h[h.Count - 1].Value);
    }

    [Fact]
    public void Engine_reports_curve_output()
    {
        var hw = new FakeBackend { Values = { ["t"] = 40 } };
        var cfg = new AppConfig
        {
            Curves = { new CurveConfig { Id = "c", SensorId = "t", Hysteresis = 0, Points = new() { new(30, 20), new(50, 60) } } },
        };
        var engine = new FanEngine(hw, cfg);
        engine.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(40, engine.GetCurveOutput("c")!.Value, 3);
        Assert.Null(engine.GetCurveOutput("gibt-es-nicht"));
    }
}
