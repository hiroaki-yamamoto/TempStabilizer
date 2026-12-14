using System.Collections.Concurrent;

namespace TempStabilizer.Core
{
  /// <summary>
  /// Thread-safe bidirectional index mapping thing IDs to room IDs with
  /// lock-free, zero-allocation O(1) room lookups via copy-on-write snapshots.
  /// </summary>
  /// <typeparam name="T">Tracked item type associated with a thing ID.</typeparam>
  public sealed class RoomStabilizationIndex<T>
  {
    private readonly object _writeLock = new object();
    private readonly Dictionary<int, int> _roomByThing =
      new Dictionary<int, int>();
    private readonly Dictionary<int, Dictionary<int, T>> _mutableByRoom =
      new Dictionary<int, Dictionary<int, T>>();
    private readonly ConcurrentDictionary<int, T[]> _snapshotsByRoom =
      new ConcurrentDictionary<int, T[]>();

    /// <summary>
    /// Gets whether the index currently contains no room registrations.
    /// </summary>
    public bool IsEmpty => _snapshotsByRoom.IsEmpty;

    /// <summary>
    /// Registers or moves <paramref name="thingId"/> into <paramref name="roomId"/>,
    /// or removes it when <paramref name="roomId"/> is <c>null</c>.
    /// </summary>
    /// <param name="thingId">Unique identifier of the tracked thing.</param>
    /// <param name="item">Item value to associate with the thing ID.</param>
    /// <param name="roomId">Target room ID, or <c>null</c> to unregister.</param>
    public void SetRoom(int thingId, T item, int? roomId)
    {
      lock (_writeLock) {
        if (_roomByThing.TryGetValue(thingId, out int existingRoomId)) {
          if (roomId.HasValue && existingRoomId == roomId.Value) {
            Dictionary<int, T> sameRoom = _mutableByRoom[existingRoomId];
            if (!EqualityComparer<T>.Default.Equals(sameRoom[thingId], item)) {
              sameRoom[thingId] = item;
              PublishSnapshotLocked(existingRoomId, sameRoom);
            }
            return;
          }
          RemoveFromRoomLocked(thingId, existingRoomId);
        }

        if (!roomId.HasValue) {
          return;
        }

        int targetRoomId = roomId.Value;
        if (!_mutableByRoom.TryGetValue(
            targetRoomId,
            out Dictionary<int, T>? targetRoom)) {
          targetRoom = new Dictionary<int, T>();
          _mutableByRoom[targetRoomId] = targetRoom;
        }

        targetRoom[thingId] = item;
        _roomByThing[thingId] = targetRoomId;
        PublishSnapshotLocked(targetRoomId, targetRoom);
      }
    }

    /// <summary>
    /// Removes <paramref name="thingId"/> from any room it is registered in.
    /// </summary>
    /// <param name="thingId">Unique identifier of the tracked thing.</param>
    public void Remove(int thingId)
    {
      lock (_writeLock) {
        if (_roomByThing.TryGetValue(thingId, out int oldRoomId)) {
          RemoveFromRoomLocked(thingId, oldRoomId);
        }
      }
    }

    /// <summary>
    /// Retrieves an immutable snapshot array of all items registered in
    /// <paramref name="roomId"/> in O(1) time without heap allocation or locking.
    /// </summary>
    /// <param name="roomId">Target room ID.</param>
    /// <param name="entries">
    /// Snapshot array of items in the room, or an empty array when none exist.
    /// </param>
    /// <returns><c>true</c> if at least one item is registered in the room.</returns>
    public bool TryGetRoomEntries(int roomId, out T[] entries)
    {
      if (_snapshotsByRoom.TryGetValue(roomId, out T[]? found)
        && found.Length > 0) {
        entries = found;
        return true;
      }

      entries = Array.Empty<T>();
      return false;
    }

    private void RemoveFromRoomLocked(int thingId, int roomId)
    {
      _roomByThing.Remove(thingId);
      if (!_mutableByRoom.TryGetValue(
          roomId,
          out Dictionary<int, T>? roomItems)) {
        return;
      }

      roomItems.Remove(thingId);
      if (roomItems.Count == 0) {
        _mutableByRoom.Remove(roomId);
        _snapshotsByRoom.TryRemove(roomId, out _);
      } else {
        PublishSnapshotLocked(roomId, roomItems);
      }
    }

    private void PublishSnapshotLocked(
      int roomId,
      Dictionary<int, T> roomItems)
    {
      var snapshot = new T[roomItems.Count];
      int index = 0;
      foreach (T value in roomItems.Values) {
        snapshot[index++] = value;
      }
      _snapshotsByRoom[roomId] = snapshot;
    }
  }
}
