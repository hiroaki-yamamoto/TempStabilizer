using System.Text;
using RimWorld;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// Formats and sends localized <see cref="LetterDefOf.ThreatSmall"/> alerts
  /// when a room topology change resets multiple stabilizers in the same room.
  /// </summary>
  internal static class TemperatureResetNotifier
  {
    /// <summary>
    /// Sends a letter listing all reset stabilizers ordered deterministically
    /// by map position and thing ID.
    /// </summary>
    /// <param name="resetGroup">Stabilizers whose target temperature was reset.</param>
    public static void SendTemperatureResetLetter(
      IReadOnlyList<CompTempStabilizer> resetGroup)
    {
      if (resetGroup == null || resetGroup.Count == 0 || Find.LetterStack == null) {
        return;
      }

      var ordered = new List<CompTempStabilizer>(resetGroup.Count);
      for (int i = 0; i < resetGroup.Count; i++) {
        CompTempStabilizer comp = resetGroup[i];
        if (comp.parent != null) {
          ordered.Add(comp);
        }
      }
      if (ordered.Count == 0) {
        return;
      }

      ordered.Sort(CompareByPositionThenId);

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

    private static int CompareByPositionThenId(
      CompTempStabilizer a,
      CompTempStabilizer b)
    {
      int cmpX = a.parent.Position.x.CompareTo(b.parent.Position.x);
      if (cmpX != 0) {
        return cmpX;
      }
      int cmpZ = a.parent.Position.z.CompareTo(b.parent.Position.z);
      return cmpZ != 0
        ? cmpZ
        : a.parent.thingIDNumber.CompareTo(b.parent.thingIDNumber);
    }
  }
}
