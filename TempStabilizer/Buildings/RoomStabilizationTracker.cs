using System.Collections.Concurrent;
using System.Text;
using RimWorld;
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
    private readonly object _roomSyncLock = new object();

    private readonly ConcurrentDictionary<int, CompTempStabilizer> _allStabilizers =
      new ConcurrentDictionary<int, CompTempStabilizer>();

    private readonly ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>> _allByRoom =
      new ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>>();

    private readonly ConcurrentDictionary<int, int> _registeredAllRoomByThing =
      new ConcurrentDictionary<int, int>();

    private readonly ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>> _activeByRoom =
      new ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>>();

    private readonly ConcurrentDictionary<int, int> _registeredRoomByThing =
      new ConcurrentDictionary<int, int>();

    private bool _isUpdatingRooms;

    /// <summary>
    /// Initializes a new tracker bound to the specified map.
    /// </summary>
    /// <param name="map">Owning RimWorld map.</param>
    public RoomStabilizationTracker(Map map)
      : base(map)
    {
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
      UnregisterFromRoomDictionary(id, _registeredAllRoomByThing, _allByRoom);
      UnregisterFromRoomDictionary(id, _registeredRoomByThing, _activeByRoom);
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
      UpdateRoomDictionaryRegistration(
        comp,
        indoorRoomId,
        _registeredAllRoomByThing,
        _allByRoom);
    }

    /// <summary>
    /// Updates the active stabilization room index for a stabilizer component.
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    /// <param name="activeRoomId">
    /// Active indoor room ID when stabilization is active, or <c>null</c> to unregister.
    /// </param>
    public void UpdateRoomRegistration(CompTempStabilizer comp, int? activeRoomId)
    {
      UpdateRoomDictionaryRegistration(
        comp,
        activeRoomId,
        _registeredRoomByThing,
        _activeByRoom);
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
      if (newComp?.parent == null || indoorRoom == null || indoorRoom.UsesOutdoorTemperature) {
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

        var existingSnapshots = new List<StabilizerStateSnapshot>(existingUnits.Count);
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
          if (Math.Abs(existing.TargetTemperature - resolvedTemp) > 0.001f) {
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
    /// Resolves the active target temperature for a room in O(1) time.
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

      if (!_activeByRoom.TryGetValue(
          room.ID,
          out ConcurrentDictionary<int, CompTempStabilizer>? comps)
        || comps.IsEmpty) {
        return false;
      }

      var snapshots = new List<StabilizerStateSnapshot>(comps.Count);
      foreach (CompTempStabilizer comp in comps.Values) {
        if (comp.IsStabilizationActiveNow) {
          snapshots.Add(comp.GetSnapshot());
        }
      }

      return StabilizationConflictResolver.TryResolveTargetTemperature(
        snapshots,
        out targetTemperature);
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
      if (_isUpdatingRooms) {
        return;
      }

      _isUpdatingRooms = true;
      try {
        var stabilizers = new List<CompTempStabilizer>(_allStabilizers.Count);
        foreach (CompTempStabilizer comp in _allStabilizers.Values) {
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
              memberStates.Add(
                new RegionMemberState(
                  member.parent.thingIDNumber,
                  member.LastIndoorRoomId,
                  member.TargetTemperature,
                  member.GetSnapshot().SequenceNumber));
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
          SendTemperatureResetLetter(resetGroupsToNotify[i]);
        }
      } finally {
        _isUpdatingRooms = false;
      }
    }

    /// <summary>
    /// Notifies all stabilizers on this map when stabilization research finishes.
    /// </summary>
    public void OnResearchUpdated()
    {
      foreach (CompTempStabilizer comp in _allStabilizers.Values) {
        comp.OnResearchStateChanged();
      }
    }

    private List<CompTempStabilizer> CollectRoomStabilizersLocked(
      int roomId,
      int? excludeThingId)
    {
      var result = new List<CompTempStabilizer>();
      if (_allByRoom.TryGetValue(
          roomId,
          out ConcurrentDictionary<int, CompTempStabilizer>? roomComps)) {
        foreach (CompTempStabilizer comp in roomComps.Values) {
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

    private static void SendTemperatureResetLetter(
      List<CompTempStabilizer> resetGroup)
    {
      if (resetGroup.Count == 0 || Find.LetterStack == null) {
        return;
      }

      var ordered = new List<CompTempStabilizer>(resetGroup);
      ordered.Sort(static (a, b) => {
        int cmpX = a.parent.Position.x.CompareTo(b.parent.Position.x);
        if (cmpX != 0) {
          return cmpX;
        }
        int cmpZ = a.parent.Position.z.CompareTo(b.parent.Position.z);
        return cmpZ != 0
          ? cmpZ
          : a.parent.thingIDNumber.CompareTo(b.parent.thingIDNumber);
      });

      var lookTargetsList = new List<Thing>(ordered.Count);
      var buildingLines = new StringBuilder();
      for (int i = 0; i < ordered.Count; i++) {
        Thing thing = ordered[i].parent;
        lookTargetsList.Add(thing);
        IntVec3 pos = thing.Position;
        buildingLines.AppendLine(
          "TempStabilizer_ResetLetterBuildingEntry".Translate(
            thing.LabelCap,
            pos.x,
            pos.z));
      }

      float defaultTemp = ordered[0].Props.defaultTargetTemperature;
      string tempStr = defaultTemp.ToStringTemperature("F0");
      TaggedString label = "TempStabilizer_ResetLetterLabel".Translate();
      TaggedString text = "TempStabilizer_ResetLetterText".Translate(
        tempStr,
        buildingLines.ToString().TrimEnd());

      Find.LetterStack.ReceiveLetter(
        label,
        text,
        LetterDefOf.ThreatSmall,
        new LookTargets(lookTargetsList));
    }

    private static void UpdateRoomDictionaryRegistration(
      CompTempStabilizer comp,
      int? roomId,
      ConcurrentDictionary<int, int> roomByThing,
      ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>> byRoom)
    {
      if (comp?.parent == null) {
        return;
      }
      int id = comp.parent.thingIDNumber;
      if (roomByThing.TryGetValue(id, out int existingRoomId)) {
        if (roomId.HasValue && existingRoomId == roomId.Value) {
          return;
        }
        UnregisterFromRoomDictionary(id, roomByThing, byRoom);
      }

      if (!roomId.HasValue) {
        return;
      }

      int targetRoomId = roomId.Value;
      ConcurrentDictionary<int, CompTempStabilizer> roomComps =
        byRoom.GetOrAdd(
          targetRoomId,
          static _ => new ConcurrentDictionary<int, CompTempStabilizer>());
      roomComps[id] = comp;
      roomByThing[id] = targetRoomId;
    }

    private static void UnregisterFromRoomDictionary(
      int thingId,
      ConcurrentDictionary<int, int> roomByThing,
      ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>> byRoom)
    {
      if (!roomByThing.TryRemove(thingId, out int oldRoomId)) {
        return;
      }
      if (byRoom.TryGetValue(
          oldRoomId,
          out ConcurrentDictionary<int, CompTempStabilizer>? roomComps)) {
        roomComps.TryRemove(thingId, out _);
        if (roomComps.IsEmpty) {
          byRoom.TryRemove(
            new KeyValuePair<int, ConcurrentDictionary<int, CompTempStabilizer>>(
              oldRoomId,
              roomComps));
        }
      }
    }
  }
}
