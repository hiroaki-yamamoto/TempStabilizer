using RimWorld;
using Verse;

namespace TempStabilizer
{
  /// <summary>
  /// RimWorld DefOf bindings for TempStabilizer research and buildings.
  /// </summary>
  [DefOf]
  public static class TempStabilizerDefOf
  {
    /// <summary>
    /// Spacer research project that unlocks room temperature stabilization mode.
    /// </summary>
    public static ResearchProjectDef TempStabilizer_TemperatureStabilization = null!;

    /// <summary>
    /// Stand-mounted TempStabilizer building definition.
    /// </summary>
    public static ThingDef TempStabilizer_Stand = null!;

    /// <summary>
    /// Wall-mounted TempStabilizer building definition.
    /// </summary>
    public static ThingDef TempStabilizer_Wall = null!;

    /// <summary>
    /// Floor-mounted TempStabilizer building definition.
    /// </summary>
    public static ThingDef TempStabilizer_Floor = null!;

    static TempStabilizerDefOf()
    {
      DefOfHelper.EnsureInitializedInCtor(typeof(TempStabilizerDefOf));
    }
  }
}
