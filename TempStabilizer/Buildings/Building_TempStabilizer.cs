using RimWorld;
using UnityEngine;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// Building class for all TempStabilizer variants (Stand, Wall, Floor),
  /// handling normal vs. disabled texture switching and per-tick updates.
  /// </summary>
  public class Building_TempStabilizer : Building
  {
    private readonly object _visualLock = new object();
    private CompTempStabilizer? _comp;
    private Graphic? _disabledGraphic;
    private bool _isDisabledVisual;
    private int _lastProcessedTick = -1;

    /// <summary>
    /// Gets the active graphic, switching to the disabled texture when outdoors.
    /// </summary>
    public override Graphic Graphic =>
      Volatile.Read(ref _isDisabledVisual) && TryGetDisabledGraphic() is Graphic disabled
        ? disabled
        : base.Graphic;

    /// <summary>
    /// Initializes component references upon spawning on a map.
    /// </summary>
    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
      _comp = GetComp<CompTempStabilizer>();
      Volatile.Write(ref _lastProcessedTick, -1);
      base.SpawnSetup(map, respawningAfterLoad);
    }

    /// <summary>
    /// Invalidates cached disabled graphic when building paint or stuff color changes.
    /// </summary>
    public override void Notify_ColorChanged()
    {
      base.Notify_ColorChanged();
      lock (_visualLock) {
        _disabledGraphic = null;
      }
      if (Spawned && Map != null) {
        DirtyMapMesh(Map);
      }
    }

    /// <summary>
    /// Switches between normal and disabled textures and dirties the map mesh on change.
    /// </summary>
    /// <param name="disabled"><c>true</c> to display the disabled texture.</param>
    public void SetDisabledVisual(bool disabled)
    {
      bool changed;
      lock (_visualLock) {
        changed = _isDisabledVisual != disabled;
        if (changed) {
          _isDisabledVisual = disabled;
        }
      }
      if (changed && Spawned && Map != null) {
        DirtyMapMesh(Map);
      }
    }

    /// <summary>
    /// Standard normal-tick entry point.
    /// </summary>
    protected override void Tick()
    {
      base.Tick();
      ProcessTickOnce();
    }

    /// <summary>
    /// Variable-rate tick entry point for RimWorld 1.7 tick throttling.
    /// </summary>
    /// <param name="delta">Elapsed ticks since last update.</param>
    protected override void TickInterval(int delta)
    {
      base.TickInterval(delta);
      ProcessTickOnce();
    }

    private void ProcessTickOnce()
    {
      int currentTick = Find.TickManager?.TicksGame ?? 0;
      if (Interlocked.Exchange(ref _lastProcessedTick, currentTick) == currentTick) {
        return;
      }
      CompTempStabilizer? comp = _comp ?? (_comp = GetComp<CompTempStabilizer>());
      comp?.OnBuildingTick(currentTick);
    }

    private Graphic? TryGetDisabledGraphic()
    {
      lock (_visualLock) {
        if (_disabledGraphic != null) {
          return _disabledGraphic;
        }
      }

      CompTempStabilizer? comp = _comp ?? (_comp = GetComp<CompTempStabilizer>());
      string? disabledPath = comp?.Props.disabledTexPath;
      if (string.IsNullOrEmpty(disabledPath) || def.graphicData == null) {
        return null;
      }

      Shader shader = def.graphicData.shaderType?.Shader
        ?? ShaderTypeDefOf.CutoutComplex.Shader;
      Graphic resolved = GraphicDatabase.Get<Graphic_Multi>(
        disabledPath,
        shader,
        def.graphicData.drawSize,
        DrawColor,
        DrawColorTwo,
        def.graphicData,
        null);

      lock (_visualLock) {
        _disabledGraphic ??= resolved;
        return _disabledGraphic;
      }
    }
  }
}
