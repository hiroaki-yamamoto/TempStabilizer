namespace TempStabilizer.Core
{
  /// <summary>
  /// Immutable view of a stabilizer's prior room association and target temperature
  /// used to evaluate region topology transitions.
  /// </summary>
  /// <param name="ThingId">Unique RimWorld thing ID of the building.</param>
  /// <param name="PreviousIndoorRoomId">
  /// Most recent known indoor room ID, or <c>-1</c> if never indoors.
  /// </param>
  /// <param name="TargetTemperature">Current target temperature in degrees Celsius.</param>
  /// <param name="SequenceNumber">Monotonic configuration sequence number.</param>
  public readonly record struct RegionMemberState(
    int ThingId,
    int PreviousIndoorRoomId,
    float TargetTemperature,
    long SequenceNumber);

  /// <summary>
  /// Pure, thread-safe coordinator for synchronizing target temperatures within a
  /// single indoor region and detecting region-change merges requiring a reset.
  /// </summary>
  public static class RegionTemperatureCoordinator
  {
    /// <summary>
    /// Maximum temperature difference in degrees Celsius treated as equal when
    /// comparing room members for synchronization or mismatch detection.
    /// </summary>
    public const float TemperatureTolerance = 0.001f;

    /// <summary>
    /// Resolves the target temperature to apply across all stabilizers in a room
    /// when a new unit is placed into an indoor room.
    /// </summary>
    /// <param name="existingRoomMembers">
    /// Snapshots of existing stabilizers already located in the destination room.
    /// </param>
    /// <param name="fallbackDefaultTemperature">
    /// Default target temperature to use when no existing units occupy the room.
    /// </param>
    /// <returns>Clamped target temperature to synchronize across the room.</returns>
    public static float ResolveTemperatureForNewPlacement(
      IEnumerable<StabilizerStateSnapshot> existingRoomMembers,
      float fallbackDefaultTemperature)
    {
      if (existingRoomMembers != null
        && StabilizationConflictResolver.TryResolveTargetTemperature(
          existingRoomMembers,
          out float resolved)) {
        return StabilizationCalculator.ClampTemperature(resolved);
      }
      return StabilizationCalculator.ClampTemperature(fallbackDefaultTemperature);
    }

    /// <summary>
    /// Determines whether a room containing multiple stabilizers must reset their
    /// target temperatures following a region/room topology update.
    /// </summary>
    /// <param name="currentRoomMembers">
    /// All stabilizers currently residing in the same indoor room.
    /// </param>
    /// <returns>
    /// <c>true</c> if at least two units share the room and they did not all
    /// previously belong to the same known indoor room with the same target temperature.
    /// </returns>
    public static bool ShouldResetRoomOnRegionChange(
      IReadOnlyList<RegionMemberState> currentRoomMembers)
    {
      if (currentRoomMembers == null || currentRoomMembers.Count < 2) {
        return false;
      }

      int firstPrevRoomId = currentRoomMembers[0].PreviousIndoorRoomId;
      if (firstPrevRoomId < 0) {
        return true;
      }

      float firstTargetTemp = currentRoomMembers[0].TargetTemperature;
      for (int i = 1; i < currentRoomMembers.Count; i++) {
        RegionMemberState member = currentRoomMembers[i];
        if (member.PreviousIndoorRoomId != firstPrevRoomId) {
          return true;
        }
        if (MathF.Abs(member.TargetTemperature - firstTargetTemp)
          > TemperatureTolerance) {
          return true;
        }
      }

      return false;
    }
  }
}
