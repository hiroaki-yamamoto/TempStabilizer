using TempStabilizer.Core;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class TemperatureControlModelTests
  {
    [Fact]
    public void NewModel_DefaultsTo21CAndStabilizationOff()
    {
      var model = new TemperatureControlModel();
      Assert.Equal(21f, model.TargetTemperature);
      Assert.False(model.StabilizationEnabled);
      Assert.False(model.HasUserSetStabilization);
    }

    [Fact]
    public void SyncResearchState_DefaultsToOnOnceResearched_UnlessUserOverrode()
    {
      var model = new TemperatureControlModel();
      Assert.False(model.SyncResearchState(false));
      Assert.False(model.StabilizationEnabled);

      Assert.True(model.SyncResearchState(true));
      Assert.True(model.StabilizationEnabled);

      model.SetStabilizationEnabled(false, true, StabilizationSequence.Next());
      Assert.False(model.StabilizationEnabled);
      Assert.True(model.HasUserSetStabilization);

      Assert.False(model.SyncResearchState(true));
      Assert.False(model.StabilizationEnabled);
    }

    [Fact]
    public void SetStabilizationEnabled_CannotEnableBeforeResearch()
    {
      var model = new TemperatureControlModel();
      bool changed = model.SetStabilizationEnabled(
        true,
        researchFinished: false,
        StabilizationSequence.Next());
      Assert.False(changed);
      Assert.False(model.StabilizationEnabled);
    }

    [Fact]
    public void IsStabilizationActive_RequiresIndoorsPoweredResearchedAndOn()
    {
      var model = new TemperatureControlModel();
      model.SyncResearchState(true);
      model.SetIndoors(true);
      model.SetPowered(true);

      Assert.True(model.IsStabilizationActive(true));
      Assert.False(model.IsStabilizationActive(false));

      model.SetIndoors(false);
      Assert.False(model.IsStabilizationActive(true));

      model.SetIndoors(true);
      model.SetPowered(false);
      Assert.False(model.IsStabilizationActive(true));
    }

    [Fact]
    public void ConcurrentUpdates_AreThreadSafe()
    {
      var model = new TemperatureControlModel();
      model.SyncResearchState(true);
      model.SetIndoors(true);
      model.SetPowered(true);

      Parallel.For(0, 500, i => {
        long seq = StabilizationSequence.Next();
        model.SetTargetTemperature(i % 2 == 0 ? 18f : 24f, seq);
        StabilizerStateSnapshot snap = model.GetSnapshot();
        Assert.InRange(snap.TargetTemperature, -273f, 2000f);
      });
    }

    [Fact]
    public void ConfigureAndSnapshot_RespectCustomBoundsAndPowerProfile()
    {
      var model = new TemperatureControlModel();
      var config = new TemperatureControlConfig(20f, -100f, 150f, 80f, 1200f);
      model.Configure(config);
      model.SetTargetTemperature(500f, StabilizationSequence.Next());
      model.SetIndoors(true);
      model.SetPowered(true);
      model.SyncResearchState(true);

      StabilizerStateSnapshot snap = model.GetSnapshot();
      Assert.Equal(150f, snap.TargetTemperature);
      Assert.True(snap.IsStabilizationActive(researchFinished: true));
      Assert.False(snap.IsStabilizationActive(researchFinished: false));
      Assert.Equal(1200f, model.GetPowerConsumptionWatts(researchFinished: true));
      Assert.Equal(80f, model.GetPowerConsumptionWatts(researchFinished: false));
    }

    [Fact]
    public void LoadState_AdvancesSequenceAndClampsTemperature()
    {
      var model = new TemperatureControlModel();
      long highSeq = StabilizationSequence.Next() + 10_000;
      model.LoadState(9999f, true, true, highSeq);

      Assert.Equal(2000f, model.TargetTemperature);
      Assert.True(model.StabilizationEnabled);
      Assert.True(model.HasUserSetStabilization);
      Assert.Equal(highSeq, model.SequenceNumber);
      Assert.True(StabilizationSequence.Next() > highSeq);
    }
  }
}
