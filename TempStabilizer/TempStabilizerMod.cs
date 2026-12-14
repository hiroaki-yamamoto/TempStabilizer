using System.Reflection;
using HarmonyLib;
using Verse;

namespace TempStabilizer
{
  /// <summary>
  /// Mod entry point responsible for applying Harmony patches at startup.
  /// </summary>
  [StaticConstructorOnStartup]
  public static class TempStabilizerMod
  {
    /// <summary>
    /// Unique Harmony instance identifier for TempStabilizer.
    /// </summary>
    public const string HarmonyId = "hiroakiyamamoto.tempstabilizer";

    static TempStabilizerMod()
    {
      var harmony = new Harmony(HarmonyId);
      harmony.PatchAll(Assembly.GetExecutingAssembly());
    }
  }
}
