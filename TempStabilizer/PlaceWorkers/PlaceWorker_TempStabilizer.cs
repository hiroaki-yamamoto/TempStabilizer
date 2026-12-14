using TempStabilizer.Buildings;
using UnityEngine;
using Verse;

namespace TempStabilizer.PlaceWorkers
{
  /// <summary>
  /// Enforces indoor-only placement (ignoring terrain/flooring) and draws the
  /// containing room boundary overlay during placement and selection.
  /// </summary>
  public sealed class PlaceWorker_TempStabilizer : PlaceWorker
  {
    private readonly object _drawCellsLock = new object();
    private readonly List<IntVec3> _reusableRoomCells = new List<IntVec3>();

    /// <summary>
    /// Validates that the target cell is indoors and does not overlap an
    /// identical non-edifice TempStabilizer variant.
    /// </summary>
    /// <param name="checkingDef">Buildable definition being placed.</param>
    /// <param name="loc">Target map cell.</param>
    /// <param name="rot">Placement rotation.</param>
    /// <param name="map">Target map.</param>
    /// <param name="thingToIgnore">Thing to ignore during check.</param>
    /// <param name="thing">Optional existing thing instance.</param>
    /// <returns>Acceptance report indicating validity or localized reason.</returns>
    public override AcceptanceReport AllowsPlacing(
      BuildableDef checkingDef,
      IntVec3 loc,
      Rot4 rot,
      Map map,
      Thing? thingToIgnore = null,
      Thing? thing = null)
    {
      if (map == null || !loc.InBounds(map)) {
        return false;
      }

      Room? room = loc.GetRoom(map);
      if (room == null || room.UsesOutdoorTemperature) {
        return new AcceptanceReport("TempStabilizer_MustBeIndoors".Translate());
      }

      List<Thing> thingsAtCell = loc.GetThingList(map);
      ThingDef? checkingThingDef = checkingDef as ThingDef;
      for (int i = 0; i < thingsAtCell.Count; i++) {
        Thing existing = thingsAtCell[i];
        if (existing == thingToIgnore || existing == thing) {
          continue;
        }
        ThingDef? existingTargetDef =
          (existing.def.entityDefToBuild as ThingDef) ?? existing.def;
        if (existingTargetDef == null) {
          continue;
        }
        if (existingTargetDef == checkingDef) {
          return new AcceptanceReport(
            "TempStabilizer_AlreadyInCell".Translate());
        }
        if (checkingThingDef != null
          && existingTargetDef.thingClass == typeof(Building_TempStabilizer)
          && existingTargetDef.altitudeLayer == checkingThingDef.altitudeLayer) {
          return new AcceptanceReport(
            "TempStabilizer_AlreadyInCell".Translate());
        }
      }

      return true;
    }

    /// <summary>
    /// Draws the containing indoor room highlight during placement and selection.
    /// </summary>
    /// <param name="def">Building ThingDef.</param>
    /// <param name="center">Building cell.</param>
    /// <param name="rot">Building rotation.</param>
    /// <param name="ghostCol">Ghost tint color.</param>
    /// <param name="thing">Selected building instance, if any.</param>
    public override void DrawGhost(
      ThingDef def,
      IntVec3 center,
      Rot4 rot,
      Color ghostCol,
      Thing? thing = null)
    {
      Map? map = thing?.Map ?? Find.CurrentMap;
      if (map == null || !center.InBounds(map)) {
        return;
      }

      Room? room = center.GetRoom(map);
      if (room == null || room.UsesOutdoorTemperature) {
        return;
      }

      lock (_drawCellsLock) {
        _reusableRoomCells.Clear();
        foreach (IntVec3 cell in room.Cells) {
          _reusableRoomCells.Add(cell);
        }
        GenDraw.DrawFieldEdges(_reusableRoomCells);
      }
    }
  }
}
