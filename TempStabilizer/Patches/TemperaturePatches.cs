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
    [HarmonyPatch(typeof(RoomTempTracker), nameof(RoomTempTracker.EqualizeTemperature))]
    private static class RoomTempTracker_EqualizeTemperature_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(Room? ___room)
      {
        if (___room == null || ___room.UsesOutdoorTemperature) {
          return;
        }
        ___room.Map
          ?.GetComponent<RoomStabilizationTracker>()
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
          __instance.Map?.GetComponent<RoomStabilizationTracker>();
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
        Map? map = b?.Map;
        if (map == null) {
          return;
        }
        RoomStabilizationTracker? tracker =
          map.GetComponent<RoomStabilizationTracker>();
        if (tracker == null || !tracker.HasAnyActiveStabilizers) {
          return;
        }

        IntVec3 pos = b!.Position;
        if (pos.InBounds(map)) {
          tracker.EnforceRoomTemperature(pos.GetRoom(map));
        }

        for (int i = 0; i < 4; i++) {
          IntVec3 adj = pos + GenAdj.CardinalDirections[i];
          if (adj.InBounds(map)) {
            tracker.EnforceRoomTemperature(adj.GetRoom(map));
          }
        }
      }
    }

    [HarmonyPatch(typeof(RegionAndRoomUpdater), "CreateOrUpdateRooms")]
    private static class RegionAndRoomUpdater_CreateOrUpdateRooms_Patch
    {
      [HarmonyPostfix]
      private static void Postfix(Map? ___map)
      {
        ___map?.GetComponent<RoomStabilizationTracker>()?.OnRoomsUpdated();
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
        maps[i].GetComponent<RoomStabilizationTracker>()?.OnResearchUpdated();
      }
    }
  }
}
