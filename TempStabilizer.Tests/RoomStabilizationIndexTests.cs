using TempStabilizer.Core;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class RoomStabilizationIndexTests
  {
    [Fact]
    public void SetRoomAndRemove_TracksEntriesAndCleansEmptyRooms()
    {
      var index = new RoomStabilizationIndex<string>();
      Assert.True(index.IsEmpty);
      Assert.False(index.TryGetRoomEntries(10, out string[] empty));
      Assert.Empty(empty);

      index.SetRoom(1, "unit-1", 10);
      index.SetRoom(2, "unit-2", 10);

      Assert.False(index.IsEmpty);
      Assert.True(index.TryGetRoomEntries(10, out string[] room10));
      Assert.Equal(2, room10.Length);
      Assert.Contains("unit-1", room10);
      Assert.Contains("unit-2", room10);

      // Moving thing 1 to room 20 removes it from room 10 without mutating old snapshot.
      index.SetRoom(1, "unit-1", 20);
      Assert.Equal(2, room10.Length);

      Assert.True(index.TryGetRoomEntries(10, out string[] updatedRoom10));
      Assert.Single(updatedRoom10);
      Assert.Equal("unit-2", updatedRoom10[0]);

      Assert.True(index.TryGetRoomEntries(20, out string[] room20));
      Assert.Single(room20);
      Assert.Equal("unit-1", room20[0]);

      // Setting null room unregisters thing 1 and cleans room 20.
      index.SetRoom(1, "unit-1", null);
      Assert.False(index.TryGetRoomEntries(20, out _));

      // Removing last item empties index completely.
      index.Remove(2);
      Assert.False(index.TryGetRoomEntries(10, out _));
      Assert.True(index.IsEmpty);
    }

    [Fact]
    public void SetRoom_SameRoomUpdatedValue_PublishesNewSnapshot()
    {
      var index = new RoomStabilizationIndex<string>();
      index.SetRoom(1, "v1", 5);
      Assert.True(index.TryGetRoomEntries(5, out string[] first));
      Assert.Equal("v1", first[0]);

      index.SetRoom(1, "v2", 5);
      Assert.True(index.TryGetRoomEntries(5, out string[] second));
      Assert.Equal("v2", second[0]);
      Assert.Equal("v1", first[0]);
    }

    [Fact]
    public void ConcurrentReadsWritesAndRemovals_RemainConsistent()
    {
      var index = new RoomStabilizationIndex<int>();

      Parallel.For(0, 1000, i => {
        int thingId = i % 32;
        int? roomId = (i % 5 == 0) ? null : (i % 7) + 1;
        index.SetRoom(thingId, thingId, roomId);

        if (index.TryGetRoomEntries((i % 7) + 1, out int[] snapshot)) {
          for (int j = 0; j < snapshot.Length; j++) {
            Assert.InRange(snapshot[j], 0, 31);
          }
        }

        if (i % 11 == 0) {
          index.Remove(thingId);
        }
      });

      for (int thingId = 0; thingId < 32; thingId++) {
        index.Remove(thingId);
      }

      Assert.True(index.IsEmpty);
    }
  }
}
