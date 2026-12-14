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
  }
}
