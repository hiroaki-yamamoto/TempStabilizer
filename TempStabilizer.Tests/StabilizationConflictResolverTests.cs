using TempStabilizer.Core;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class StabilizationConflictResolverTests
  {
    [Fact]
    public void TryResolveTargetTemperature_Empty_ReturnsFalse()
    {
      bool ok = StabilizationConflictResolver.TryResolveTargetTemperature(
        Array.Empty<StabilizerStateSnapshot>(),
        out _);
      Assert.False(ok);
    }

    [Fact]
    public void TryResolveTargetTemperature_SelectsHighestSequenceNumber()
    {
      var snapshots = new[] {
        new StabilizerStateSnapshot(18f, true, true, true, true, 10),
        new StabilizerStateSnapshot(42f, true, true, true, true, 30),
        new StabilizerStateSnapshot(21f, true, true, true, true, 20),
      };

      bool ok = StabilizationConflictResolver.TryResolveTargetTemperature(
        snapshots,
        out float resolved);

      Assert.True(ok);
      Assert.Equal(42f, resolved);
    }

    [Fact]
    public void TryResolveTargetTemperature_SpanOverload_MatchesEnumerable()
    {
      StabilizerStateSnapshot[] snapshots = {
        new StabilizerStateSnapshot(10f, true, true, true, true, 5),
        new StabilizerStateSnapshot(35f, true, true, true, true, 12),
        new StabilizerStateSnapshot(20f, true, true, true, true, 8),
      };

      bool ok = StabilizationConflictResolver.TryResolveTargetTemperature(
        snapshots.AsSpan(),
        out float resolved);

      Assert.True(ok);
      Assert.Equal(35f, resolved);
    }
  }

  public sealed class SetTemperatureDialogModelTests
  {
    [Fact]
    public void DialogModel_SupportsStepResetAndClampedConfirm()
    {
      var dialog = new SetTemperatureDialogModel(21f);
      Assert.Equal("21", dialog.InputBuffer);

      Assert.Equal(31, dialog.ApplyStep(10));
      Assert.Equal(30, dialog.ApplyStep(-1));
      Assert.Equal("30", dialog.InputBuffer);

      Assert.Equal(21, dialog.Reset());
      Assert.Equal("21", dialog.InputBuffer);

      dialog.UpdateBuffer("abc9999");
      Assert.Equal("9999", dialog.InputBuffer);
      Assert.Equal(2000f, dialog.Confirm());

      dialog.UpdateBuffer("-999");
      Assert.Equal(-273f, dialog.Confirm());
    }

    [Fact]
    public void DialogModel_RespectsCustomConfigAndConcurrentAccess()
    {
      var config = new TemperatureControlConfig(18f, -50f, 100f, 50f, 1500f);
      var dialog = new SetTemperatureDialogModel(20f, config);

      Assert.Equal(18, dialog.Reset());
      dialog.UpdateBuffer("999");
      Assert.Equal(100f, dialog.Confirm());

      Parallel.For(0, 200, i => {
        if (i % 3 == 0) {
          dialog.ApplyStep(1);
        } else if (i % 3 == 1) {
          dialog.UpdateBuffer((i - 100).ToString());
        } else {
          dialog.Reset();
        }
        Assert.InRange(dialog.CurrentTemperature, -50, 100);
      });
    }
  }
}
