using TempStabilizer.Core;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class RegionTemperatureCoordinatorTests
  {
    [Fact]
    public void ResolveTemperatureForNewPlacement_EmptyRoom_UsesClampedFallback()
    {
      float resolved = RegionTemperatureCoordinator.ResolveTemperatureForNewPlacement(
        Array.Empty<StabilizerStateSnapshot>(),
        21f);

      Assert.Equal(21f, resolved);
    }

    [Fact]
    public void ResolveTemperatureForNewPlacement_ExistingUnitInRoom_AdoptsExistingTemperature()
    {
      var existing = new[] {
        new StabilizerStateSnapshot(-12f, false, false, true, true, 10),
      };

      float resolved = RegionTemperatureCoordinator.ResolveTemperatureForNewPlacement(
        existing,
        21f);

      Assert.Equal(-12f, resolved);
    }

    [Fact]
    public void ResolveTemperatureForNewPlacement_MultipleExistingUnits_UsesHighestSequence()
    {
      var existing = new[] {
        new StabilizerStateSnapshot(15f, true, true, true, true, 10),
        new StabilizerStateSnapshot(28f, true, true, true, true, 25),
      };

      float resolved = RegionTemperatureCoordinator.ResolveTemperatureForNewPlacement(
        existing,
        21f);

      Assert.Equal(28f, resolved);
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_ZeroOrOneUnit_ReturnsFalse()
    {
      Assert.False(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(
          Array.Empty<RegionMemberState>()));

      Assert.False(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(
          new[] { new RegionMemberState(1, 10, 15f, 1) }));

      Assert.False(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(
          new[] { new RegionMemberState(1, -1, 15f, 1) }));
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_TwoUnitsFromDifferentRooms_ReturnsTrue()
    {
      var members = new[] {
        new RegionMemberState(1, 10, 15f, 1),
        new RegionMemberState(2, 20, 30f, 2),
      };

      Assert.True(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(members));
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_TwoUnitsFromDifferentRoomsWithSameTemp_ReturnsTrue()
    {
      var members = new[] {
        new RegionMemberState(1, 10, 21f, 1),
        new RegionMemberState(2, 20, 21f, 2),
      };

      Assert.True(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(members));
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_UnitFromOutdoorsEntersRoomWithExistingUnit_ReturnsTrue()
    {
      var members = new[] {
        new RegionMemberState(1, -1, 15f, 1),
        new RegionMemberState(2, 10, 15f, 2),
      };

      Assert.True(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(members));
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_UnitsAlreadyInSameRoomWithSameTemp_ReturnsFalse()
    {
      var members = new[] {
        new RegionMemberState(1, 10, 15f, 1),
        new RegionMemberState(2, 10, 15f, 2),
      };

      Assert.False(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(members));
    }

    [Fact]
    public void ShouldResetRoomOnRegionChange_UnitsInSameRoomWithMismatchedTemp_ReturnsTrue()
    {
      var members = new[] {
        new RegionMemberState(1, 10, 15f, 1),
        new RegionMemberState(2, 10, 25f, 2),
      };

      Assert.True(
        RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(members));
    }
  }
}
