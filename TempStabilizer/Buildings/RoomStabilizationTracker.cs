using System.Collections.Concurrent;
using TempStabilizer.Core;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// Per-map registry indexing active TempStabilizer units by room ID for O(1)
  /// temperature stabilization checks during room temperature updates.
  /// </summary>
  public sealed class RoomStabilizationTracker : MapComponent
  {
    private readonly ConcurrentDictionary<int, CompTempStabilizer> _allStabilizers =
      new ConcurrentDictionary<int, CompTempStabilizer>();

    private readonly ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>> _activeByRoom =
      new ConcurrentDictionary<int, ConcurrentDictionary<int, CompTempStabilizer>>();

    private readonly ConcurrentDictionary<int, int> _registeredRoomByThing =
      new ConcurrentDictionary<int, int>();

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
      UnregisterFromRoom(id);
    }

    /// <summary>
    /// Updates the active room index for a stabilizer component.
    /// </summary>
    /// <param name="comp">Stabilizer component instance.</param>
    /// <param name="activeRoomId">
    /// Active indoor room ID when stabilization is active, or <c>null</c> to unregister.
    /// </param>
    public void UpdateRoomRegistration(CompTempStabilizer comp, int? activeRoomId)
    {
      if (comp?.parent == null) {
        return;
      }
      int id = comp.parent.thingIDNumber;
      if (_registeredRoomByThing.TryGetValue(id, out int existingRoomId)) {
        if (activeRoomId.HasValue && existingRoomId == activeRoomId.Value) {
          return;
        }
        UnregisterFromRoom(id);
      }

      if (!activeRoomId.HasValue) {
        return;
      }

      int targetRoomId = activeRoomId.Value;
      ConcurrentDictionary<int, CompTempStabilizer> roomComps =
        _activeByRoom.GetOrAdd(
          targetRoomId,
          static _ => new ConcurrentDictionary<int, CompTempStabilizer>());
      roomComps[id] = comp;
      _registeredRoomByThing[id] = targetRoomId;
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
    /// Re-evaluates all stabilizers on this map after room topology updates.
    /// </summary>
    public void OnRoomsUpdated()
    {
      foreach (CompTempStabilizer comp in _allStabilizers.Values) {
        comp.EvaluateEnvironment(forceImmediate: false);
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

    private void UnregisterFromRoom(int thingId)
    {
      if (!_registeredRoomByThing.TryRemove(thingId, out int oldRoomId)) {
        return;
      }
      if (_activeByRoom.TryGetValue(
          oldRoomId,
          out ConcurrentDictionary<int, CompTempStabilizer>? roomComps)) {
        roomComps.TryRemove(thingId, out _);
        if (roomComps.IsEmpty) {
          _activeByRoom.TryRemove(
            new KeyValuePair<int, ConcurrentDictionary<int, CompTempStabilizer>>(
              oldRoomId,
              roomComps));
        }
      }
    }
  }
}
