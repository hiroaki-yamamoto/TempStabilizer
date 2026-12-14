namespace TempStabilizer.Core
{
  /// <summary>
  /// Resolves target temperature deterministically when multiple active
  /// stabilization-ON units share the same room.
  /// </summary>
  public static class StabilizationConflictResolver
  {
    /// <summary>
    /// Determines whether a candidate sequence number should replace the current best.
    /// </summary>
    /// <param name="hasBest">Whether a valid candidate has already been observed.</param>
    /// <param name="bestSequence">Highest sequence number observed so far.</param>
    /// <param name="candidateSequence">Sequence number of the candidate being evaluated.</param>
    /// <returns><c>true</c> if the candidate should become the new preferred selection.</returns>
    public static bool IsPreferredCandidate(
      bool hasBest,
      long bestSequence,
      long candidateSequence)
    {
      return !hasBest || candidateSequence >= bestSequence;
    }

    /// <summary>
    /// Resolves the target temperature from a span of active stabilizer snapshots
    /// without heap allocation.
    /// </summary>
    /// <param name="activeSnapshots">Active stabilizers in the room.</param>
    /// <param name="resolvedTemperature">Resolved target temperature if any active unit exists.</param>
    /// <returns><c>true</c> if at least one active snapshot was provided.</returns>
    public static bool TryResolveTargetTemperature(
      ReadOnlySpan<StabilizerStateSnapshot> activeSnapshots,
      out float resolvedTemperature)
    {
      bool found = false;
      long bestSeq = long.MinValue;
      float bestTemp = TemperatureControlConstants.DefaultTargetTemperature;

      for (int i = 0; i < activeSnapshots.Length; i++) {
        StabilizerStateSnapshot snapshot = activeSnapshots[i];
        if (IsPreferredCandidate(found, bestSeq, snapshot.SequenceNumber)) {
          found = true;
          bestSeq = snapshot.SequenceNumber;
          bestTemp = snapshot.TargetTemperature;
        }
      }

      resolvedTemperature = bestTemp;
      return found;
    }

    /// <summary>
    /// Resolves the target temperature from a sequence of active stabilizer snapshots.
    /// Selects the snapshot with the highest <see cref="StabilizerStateSnapshot.SequenceNumber"/>.
    /// </summary>
    /// <param name="activeSnapshots">Active stabilizers in the room.</param>
    /// <param name="resolvedTemperature">Resolved target temperature if any active unit exists.</param>
    /// <returns><c>true</c> if at least one active snapshot was provided.</returns>
    public static bool TryResolveTargetTemperature(
      IEnumerable<StabilizerStateSnapshot>? activeSnapshots,
      out float resolvedTemperature)
    {
      bool found = false;
      long bestSeq = long.MinValue;
      float bestTemp = TemperatureControlConstants.DefaultTargetTemperature;

      if (activeSnapshots != null) {
        foreach (StabilizerStateSnapshot snapshot in activeSnapshots) {
          if (IsPreferredCandidate(found, bestSeq, snapshot.SequenceNumber)) {
            found = true;
            bestSeq = snapshot.SequenceNumber;
            bestTemp = snapshot.TargetTemperature;
          }
        }
      }

      resolvedTemperature = bestTemp;
      return found;
    }
  }
}
