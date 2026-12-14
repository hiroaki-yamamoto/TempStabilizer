namespace TempStabilizer.Core
{
  /// <summary>
  /// Resolves target temperature deterministically when multiple active
  /// stabilization-ON units share the same room.
  /// </summary>
  public static class StabilizationConflictResolver
  {
    /// <summary>
    /// Resolves the target temperature from a sequence of active stabilizer snapshots.
    /// Selects the snapshot with the highest <see cref="StabilizerStateSnapshot.SequenceNumber"/>.
    /// </summary>
    /// <param name="activeSnapshots">Active stabilizers in the room.</param>
    /// <param name="resolvedTemperature">Resolved target temperature if any active unit exists.</param>
    /// <returns><c>true</c> if at least one active snapshot was provided.</returns>
    public static bool TryResolveTargetTemperature(
      IEnumerable<StabilizerStateSnapshot> activeSnapshots,
      out float resolvedTemperature)
    {
      bool found = false;
      long bestSeq = long.MinValue;
      float bestTemp = TemperatureControlConstants.DefaultTargetTemperature;

      foreach (StabilizerStateSnapshot snapshot in activeSnapshots) {
        if (!found || snapshot.SequenceNumber >= bestSeq) {
          found = true;
          bestSeq = snapshot.SequenceNumber;
          bestTemp = snapshot.TargetTemperature;
        }
      }

      resolvedTemperature = bestTemp;
      return found;
    }
  }
}
