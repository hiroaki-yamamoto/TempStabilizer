using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TempStabilizer.Core;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// Per-map registry indexing TempStabilizer units by room ID for O(1)
  /// temperature stabilization checks, same-room temperature synchronization,
  /// and region-change reset notifications.
  /// </summary>
  public sealed class RoomStabilizationTracker : MapComponent
  {
    private static readonly ConditionalWeakTable<Map, RoomStabilizationTracker>
      TrackersByMap = new ConditionalWeakTable<Map, RoomStabilizationTracker>();

    private readonly object _roomSyncLock = new object();

    private readonly ConcurrentDictionary<int, CompTempStabilizer>
      _allStabilizers = new ConcurrentDictionary<int, CompTempStabilizer>();

    private readonly RoomStabilizationIndex<CompTempStabilizer> _allByRoom =
      new RoomStabilizationIndex<CompTempStabilizer>();

    private readonly RoomStabilizationIndex<CompTempStabilizer> _activeByRoom =
      new RoomStabilizationIndex<CompTempStabilizer>();

    private int _isUpdatingRooms;

    /// <summary>
    /// Initializes a new tracker bound to the specified map.
    /// </summary>
    /// <param name="map">Owning RimWorld map.</param>
    public RoomStabilizationTracker(Map map)
      : base(map)
    {
      if (map != null) {
        TrackersByMap.AddOrUpdate(map, this);
      }
    }

    /// <summary>
    /// Resolves the <see cref="RoomStabilizationTracker"/> for <paramref name="map"/>
    /// in O(1) time using a thread-safe weak cache, avoiding per-tick linear scans
    /// of <see cref="Map.components"/>.
    /// </summary>
    /// <param name="map">Target RimWorld map.</param>
    /// <returns>The map's tracker instance, or <c>null</c> if unavailable.</returns>
    public static RoomStabilizationTracker? ForMap(Map? map)
    {
      if (map == null) {
        return null;
      }
      if (TrackersByMap.TryGetValue(map, out RoomStabilizationTracker? cached)) {
        return cached;
      }
      RoomStabilizationTracker? tracker =
        map.GetComponent<RoomStabilizationTracker>();
      if (tracker != null) {
        TrackersByMap.AddOrUpdate(map, tracker);
      }
      return tracker;
    }

    /// <summary>
    /// Gets whether any stabilizer on this map is actively holding room temperature.
    /// </summary>
    public bool HasAnyActiveStabilizers => !_activeByRoom.IsEmpty;

    /// <summary>
    /// Registers a spawned TempStabilizer component with this map tracker.
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    public void TrackStabilizer(CompTempStabilizer comp)
    {
      if (comp?.parent == null) {
        return;
      }
      _allStabilizers[comp.parent.thingIDNumber] = comp;
    }

    /// <summary>
    /// Removes a despawned or destroyed TempStabilizer from all map indexes.
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    public void UntrackStabilizer(CompTempStabilizer comp)
    {
      if (comp?.parent == null) {
        return;
      }
      int id = comp.parent.thingIDNumber;
      _allStabilizers.TryRemove(id, out _);
      _allByRoom.Remove(id);
      _activeByRoom.Remove(id);
    }

    /// <summary>
    /// Updates the indoor room index for all stabilizers (regardless of mode or power).
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    /// <param name="indoorRoomId">
    /// Indoor room ID, or <c>null</c> when outdoors or despawned.
    /// </param>
    public void UpdateAllRoomRegistration(
      CompTempStabilizer comp,
      int? indoorRoomId)
    {
      if (comp?.parent == null) {
        return;
      }
      _allByRoom.SetRoom(comp.parent.thingIDNumber, comp, indoorRoomId);
    }

    /// <summary>
    /// Updates the active stabilization room index for a stabilizer component.
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    /// <param name="activeRoomId">
    /// Active indoor room ID when stabilization is active, or <c>null</c> to unregister.
    /// </param>
    public void UpdateRoomRegistration(
      CompTempStabilizer comp,
      int? activeRoomId)
    {
      if (comp?.parent == null) {
        return;
      }
      _activeByRoom.SetRoom(comp.parent.thingIDNumber, comp, activeRoomId);
    }

    /// <summary>
    /// Synchronizes target temperature across all stabilizers in <paramref name="indoorRoom"/>
    /// when a new stabilizer is placed into the room.
    /// </summary>
    /// <param name="newComp">Newly placed stabilizer component.</param>
    /// <param name="indoorRoom">Containing indoor room.</param>
    public void SyncNewPlacementInRoom(
      CompTempStabilizer newComp,
      Room indoorRoom)
    {
      if (newComp?.parent == null
        || indoorRoom == null
        || indoorRoom.UsesOutdoorTemperature) {
        return;
      }

      List<CompTempStabilizer> existingUnits;
      lock (_roomSyncLock) {
        existingUnits = CollectRoomStabilizersLocked(
          indoorRoom.ID,
          excludeThingId: newComp.parent.thingIDNumber);
        if (existingUnits.Count == 0) {
          return;
        }

        var existingSnapshots =
          new List<StabilizerStateSnapshot>(existingUnits.Count);
        for (int i = 0; i < existingUnits.Count; i++) {
          existingSnapshots.Add(existingUnits[i].GetSnapshot());
        }

        float resolvedTemp =
          RegionTemperatureCoordinator.ResolveTemperatureForNewPlacement(
            existingSnapshots,
            newComp.Props.defaultTargetTemperature);

        newComp.ApplySynchronizedTargetTemperature(
          resolvedTemp,
          StabilizationSequence.Next());

        for (int i = 0; i < existingUnits.Count; i++) {
          CompTempStabilizer existing = existingUnits[i];
          if (MathF.Abs(existing.TargetTemperature - resolvedTemp)
            > RegionTemperatureCoordinator.TemperatureTolerance) {
            existing.ApplySynchronizedTargetTemperature(
              resolvedTemp,
              StabilizationSequence.Next());
          }
        }
      }

      for (int i = 0; i < existingUnits.Count; i++) {
        existingUnits[i].EvaluateEnvironment(forceImmediate: true);
      }
    }

    /// <summary>
    /// Applies a configured target temperature to all stabilizers in the same indoor room.
    /// </summary>
    /// <param name="indoorRoom">Containing indoor room.</param>
    /// <param name="targetTemperature">Confirmed clamped target temperature.</param>
    /// <param name="sourceComp">Stabilizer whose UI action initiated the change.</param>
    public void ApplyTargetTemperatureToRoom(
      Room indoorRoom,
      float targetTemperature,
      CompTempStabilizer sourceComp)
    {
      if (indoorRoom == null || indoorRoom.UsesOutdoorTemperature) {
        return;
      }

      float clamped = StabilizationCalculator.ClampTemperature(targetTemperature);
      List<CompTempStabilizer> targets;
      lock (_roomSyncLock) {
        targets = CollectRoomStabilizersLocked(
          indoorRoom.ID,
          excludeThingId: null);
        if (sourceComp?.parent != null && !targets.Contains(sourceComp)) {
          targets.Add(sourceComp);
        }

        for (int i = 0; i < targets.Count; i++) {
          targets[i].ApplySynchronizedTargetTemperature(
            clamped,
            StabilizationSequence.Next());
        }
      }

      for (int i = 0; i < targets.Count; i++) {
        targets[i].EvaluateEnvironment(forceImmediate: true);
      }
    }

    /// <summary>
    /// Resolves the active target temperature for a room in O(1) time without
    /// heap allocation.
    /// </summary>
    /// <param name="room">Target room.</param>
    /// <param name="targetTemperature">Resolved target temperature if active.</param>
    /// <returns><c>true</c> if at least one active stabilizer locks this room.</returns>
    public bool TryGetStabilizedTargetTemperature(
      Room? room,
      out float targetTemperature)
    {
      targetTemperature = TemperatureControlConstants.DefaultTargetTemperature;
      if (room == null || room.UsesOutdoorTemperature || _activeByRoom.IsEmpty) {
        return false;
      }

      if (!_activeByRoom.TryGetRoomEntries(
          room.ID,
          out CompTempStabilizer[] comps)) {
        return false;
      }

      bool researched = CompTempStabilizer.IsStabilizationResearchFinished;
      if (!researched) {
        return false;
      }

      bool found = false;
      long bestSeq = long.MinValue;
      float bestTemp = TemperatureControlConstants.DefaultTargetTemperature;

      for (int i = 0; i < comps.Length; i++) {
        CompTempStabilizer comp = comps[i];
        if (comp.parent == null || !comp.parent.Spawned) {
          continue;
        }
        StabilizerStateSnapshot snapshot = comp.GetSnapshot();
        if (!snapshot.IsStabilizationActive(researched)) {
          continue;
        }
        if (StabilizationConflictResolver.IsPreferredCandidate(
            found,
            bestSeq,
            snapshot.SequenceNumber)) {
          found = true;
          bestSeq = snapshot.SequenceNumber;
          bestTemp = snapshot.TargetTemperature;
        }
      }

      targetTemperature = bestTemp;
      return found;
    }

    /// <summary>
    /// Immediately enforces the stabilized target temperature on <paramref name="room"/>
    /// if it is actively stabilized.
    /// </summary>
    /// <param name="room">Room to enforce.</param>
    public void EnforceRoomTemperature(Room? room)
    {
      if (room == null || room.UsesOutdoorTemperature) {
        return;
      }
      if (TryGetStabilizedTargetTemperature(room, out float target)
        && room.Temperature != target) {
        room.Temperature = target;
      }
    }

    /// <summary>
    /// Re-evaluates all stabilizers on this map after room topology updates,
    /// resetting target temperatures and sending a ThreatSmall letter if a region
    /// change placed multiple stabilizers into the same indoor room.
    /// </summary>
    public void OnRoomsUpdated()
    {
      if (Interlocked.CompareExchange(ref _isUpdatingRooms, 1, 0) != 0) {
        return;
      }

      try {
        var stabilizers = new List<CompTempStabilizer>(_allStabilizers.Count);
        foreach (KeyValuePair<int, CompTempStabilizer> kvp in _allStabilizers) {
          CompTempStabilizer comp = kvp.Value;
          if (comp.IsSpawnInitialized
            && comp.parent != null
            && comp.parent.Spawned) {
            stabilizers.Add(comp);
          }
        }

        if (Current.ProgramState != ProgramState.Playing) {
          for (int i = 0; i < stabilizers.Count; i++) {
            CompTempStabilizer comp = stabilizers[i];
            Room? indoorRoom = comp.GetCurrentIndoorRoom();
            if (indoorRoom != null) {
              comp.SetLastIndoorRoomId(indoorRoom.ID);
            }
            comp.EvaluateEnvironment(forceImmediate: false);
          }
          return;
        }

        var resetThingIds = new HashSet<int>();
        var resetGroupsToNotify = new List<List<CompTempStabilizer>>();

        lock (_roomSyncLock) {
          var indoorGroups = new Dictionary<int, List<CompTempStabilizer>>();
          for (int i = 0; i < stabilizers.Count; i++) {
            CompTempStabilizer comp = stabilizers[i];
            Room? indoorRoom = comp.GetCurrentIndoorRoom();
            if (indoorRoom == null) {
              continue;
            }
            if (comp.AwaitingInitialRoomAfterLoad) {
              comp.SetLastIndoorRoomId(indoorRoom.ID);
            }
            if (!indoorGroups.TryGetValue(
                indoorRoom.ID,
                out List<CompTempStabilizer>? group)) {
              group = new List<CompTempStabilizer>();
              indoorGroups[indoorRoom.ID] = group;
            }
            group.Add(comp);
          }

          foreach (KeyValuePair<int, List<CompTempStabilizer>> kvp in indoorGroups) {
            int roomId = kvp.Key;
            List<CompTempStabilizer> group = kvp.Value;

            var memberStates = new List<RegionMemberState>(group.Count);
            for (int i = 0; i < group.Count; i++) {
              CompTempStabilizer member = group[i];
              StabilizerStateSnapshot snap = member.GetSnapshot();
              memberStates.Add(
                new RegionMemberState(
                  member.parent.thingIDNumber,
                  member.LastIndoorRoomId,
                  snap.TargetTemperature,
                  snap.SequenceNumber));
            }

            if (RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange(
                memberStates)) {
              for (int i = 0; i < group.Count; i++) {
                CompTempStabilizer member = group[i];
                member.ResetTargetTemperatureToDefault();
                resetThingIds.Add(member.parent.thingIDNumber);
              }
              resetGroupsToNotify.Add(group);
            }

            for (int i = 0; i < group.Count; i++) {
              group[i].SetLastIndoorRoomId(roomId);
            }
          }
        }

        for (int i = 0; i < stabilizers.Count; i++) {
          CompTempStabilizer comp = stabilizers[i];
          bool wasReset = resetThingIds.Contains(comp.parent.thingIDNumber);
          comp.EvaluateEnvironment(forceImmediate: wasReset);
        }

        for (int i = 0; i < resetGroupsToNotify.Count; i++) {
          TemperatureResetNotifier.SendTemperatureResetLetter(
            resetGroupsToNotify[i]);
        }
      } finally {
        Volatile.Write(ref _isUpdatingRooms, 0);
      }
    }

    /// <summary>
    /// Notifies all stabilizers on this map when stabilization research finishes.
    /// </summary>
    public void OnResearchUpdated()
    {
      foreach (KeyValuePair<int, CompTempStabilizer> kvp in _allStabilizers) {
        kvp.Value.OnResearchStateChanged();
      }
    }

    private List<CompTempStabilizer> CollectRoomStabilizersLocked(
      int roomId,
      int? excludeThingId)
    {
      var result = new List<CompTempStabilizer>();
      if (_allByRoom.TryGetRoomEntries(
          roomId,
          out CompTempStabilizer[] roomComps)) {
        for (int i = 0; i < roomComps.Length; i++) {
          CompTempStabilizer comp = roomComps[i];
          if (comp.parent == null || !comp.parent.Spawned) {
            continue;
          }
          if (excludeThingId.HasValue
            && comp.parent.thingIDNumber == excludeThingId.Value) {
            continue;
          }
          Room? currentRoom = comp.GetCurrentIndoorRoom();
          if (currentRoom != null && currentRoom.ID == roomId) {
            result.Add(comp);
          }
        }
      }
      return result;
    }
  }
}
