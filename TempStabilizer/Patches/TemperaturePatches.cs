using HarmonyLib;
using RimWorld;
using TempStabilizer.Buildings;
using Verse;

namespace TempStabilizer.Patches
{
  /// <summary>
  /// Harmony patches preserving constant temperature in stabilized rooms and
  /// reacting immediately to room topology and research completions.
  /// </summary>
  internal static class TemperaturePatches
  {
    private const int SeenRoomStackCapacity = 16;

    [HarmonyPatch(typeof(RoomTempTracker), nameof(RoomTempTracker.EqualizeTemperature))]
    private static class RoomTempTracker_EqualizeTemperature_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(Room? ___room)
      {
        if (___room == null || ___room.UsesOutdoorTemperature) {
          return;
        }
        RoomStabilizationTracker.ForMap(___room.Map)
          ?.EnforceRoomTemperature(___room);
      }
    }

    [HarmonyPatch(typeof(Room), nameof(Room.PushHeat))]
    private static class Room_PushHeat_Patch
    {
      [HarmonyPrefix]
      private static bool Prefix(Room __instance)
      {
        if (__instance == null || __instance.UsesOutdoorTemperature) {
          return true;
        }
        RoomStabilizationTracker? tracker =
          RoomStabilizationTracker.ForMap(__instance.Map);
        if (tracker != null
          && tracker.TryGetStabilizedTargetTemperature(
            __instance,
            out float target)) {
          if (__instance.Temperature != target) {
            __instance.Temperature = target;
          }
          return false;
        }
        return true;
      }
    }

    [HarmonyPatch(
      typeof(GenTemperature),
      nameof(GenTemperature.EqualizeTemperaturesThroughBuilding))]
    private static class GenTemperature_EqualizeTemperaturesThroughBuilding_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(Building? b)
      {
        if (b == null || b.Map == null) {
          return;
        }
        Map map = b.Map;
        RoomStabilizationTracker? tracker =
          RoomStabilizationTracker.ForMap(map);
        if (tracker == null || !tracker.HasAnyActiveStabilizers) {
          return;
        }

        Span<int> seenRoomIds = stackalloc int[SeenRoomStackCapacity];
        int seenCount = 0;

        CellRect occupied = b.OccupiedRect();
        if (occupied.Width == 1 && occupied.Height == 1) {
          IntVec3 pos = b.Position;
          EnforceCellRoomOnce(map, tracker, pos, seenRoomIds, ref seenCount);
          for (int i = 0; i < 4; i++) {
            EnforceCellRoomOnce(
              map,
              tracker,
              pos + GenAdj.CardinalDirections[i],
              seenRoomIds,
              ref seenCount);
          }
          return;
        }

        CellRect area = occupied.ExpandedBy(1);
        for (int z = area.minZ; z <= area.maxZ; z++) {
          for (int x = area.minX; x <= area.maxX; x++) {
            EnforceCellRoomOnce(
              map,
              tracker,
              new IntVec3(x, 0, z),
              seenRoomIds,
              ref seenCount);
          }
        }
      }

      private static void EnforceCellRoomOnce(
        Map map,
        RoomStabilizationTracker tracker,
        IntVec3 cell,
        Span<int> seenRoomIds,
        ref int seenCount)
      {
        if (!cell.InBounds(map)) {
          return;
        }
        Room? room = cell.GetRoom(map);
        if (room == null || room.UsesOutdoorTemperature) {
          return;
        }

        int roomId = room.ID;
        for (int i = 0; i < seenCount; i++) {
          if (seenRoomIds[i] == roomId) {
            return;
          }
        }
        if (seenCount < seenRoomIds.Length) {
          seenRoomIds[seenCount++] = roomId;
        }
        tracker.EnforceRoomTemperature(room);
      }
    }

    [HarmonyPatch(typeof(RegionAndRoomUpdater), "CreateOrUpdateRooms")]
    private static class RegionAndRoomUpdater_CreateOrUpdateRooms_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(Map? ___map)
      {
        RoomStabilizationTracker.ForMap(___map)?.OnRoomsUpdated();
      }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    private static class ResearchManager_FinishProject_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(ResearchProjectDef? proj)
      {
        if (proj != TempStabilizerDefOf.TempStabilizer_TemperatureStabilization) {
          return;
        }
        NotifyAllMapsResearchUpdated();
      }
    }

    [HarmonyPatch(
      typeof(ResearchManager),
      nameof(ResearchManager.DebugSetAllProjectsFinished))]
    private static class ResearchManager_DebugSetAllProjectsFinished_Patch
    {
      [HarmonyPostfix]
      private static void Postfix()
      {
        NotifyAllMapsResearchUpdated();
      }
    }

    private static void NotifyAllMapsResearchUpdated()
    {
      List<Map>? maps = Find.Maps;
      if (maps == null) {
        return;
      }
      for (int i = 0; i < maps.Count; i++) {
        RoomStabilizationTracker.ForMap(maps[i])?.OnResearchUpdated();
      }
    }
  }
}
