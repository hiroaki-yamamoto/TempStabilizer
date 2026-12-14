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
  }
}
