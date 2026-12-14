using System.Text;
using RimWorld;
using TempStabilizer.Core;
using TempStabilizer.UI;
using UnityEngine;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// ThingComp managing target temperature, research-gated stabilization mode,
  /// power consumption, Gizmos, and room temperature control.
  /// </summary>
  [StaticConstructorOnStartup]
  public sealed class CompTempStabilizer : ThingComp
  {
    private static readonly Texture2D SetRoomTempIcon =
      ContentFinder<Texture2D>.Get("UI/Commands/SetRoomTemp", reportFailure: false);

    private static readonly Texture2D StabilizeRoomTempIcon =
      ContentFinder<Texture2D>.Get(
        "UI/Commands/StabilizeRoomTemp",
        reportFailure: false);

    private readonly TemperatureControlModel _model = new TemperatureControlModel();
    private CompPowerTrader? _powerTrader;
    private int _lastRoomId = -1;
    private int _lastIndoorRoomId = -1;
    private bool _lastIsIndoors = true;
    private bool _awaitingInitialRoomAfterLoad;
    private bool _isSpawnInitialized;
    private int _lastThermalTick;

    /// <summary>
    /// Gets the strongly typed XML properties for this component.
    /// </summary>
    public CompProperties_TempStabilizer Props =>
      (CompProperties_TempStabilizer)props;

    /// <summary>
    /// Gets whether the Temperature Stabilization research project is finished.
    /// </summary>
    public static bool IsStabilizationResearchFinished =>
      TempStabilizerDefOf.TempStabilizer_TemperatureStabilization?.IsFinished
      == true;

    /// <summary>
    /// Gets whether this unit is actively stabilizing its room right now.
    /// </summary>
    public bool IsStabilizationActiveNow =>
      parent != null
      && parent.Spawned
      && _model.IsStabilizationActive(IsStabilizationResearchFinished);

    /// <summary>
    /// Gets the current configured target temperature in degrees Celsius.
    /// </summary>
    public float TargetTemperature => _model.TargetTemperature;

    internal int LastIndoorRoomId => _lastIndoorRoomId;

    internal bool AwaitingInitialRoomAfterLoad => _awaitingInitialRoomAfterLoad;

    internal bool IsSpawnInitialized => _isSpawnInitialized;

    internal void SetLastIndoorRoomId(int roomId)
    {
      _lastIndoorRoomId = roomId;
      _awaitingInitialRoomAfterLoad = false;
    }

    internal Room? GetCurrentIndoorRoom()
    {
      if (parent == null
        || !parent.Spawned
        || parent.Map == null
        || !parent.Position.InBounds(parent.Map)) {
        return null;
      }
      Room? room = parent.Position.GetRoom(parent.Map);
      return room != null && !room.UsesOutdoorTemperature ? room : null;
    }

    internal void ApplySynchronizedTargetTemperature(
      float newTemperature,
      long sequenceNumber)
    {
      _model.SetTargetTemperature(newTemperature, sequenceNumber);
    }

    internal void ResetTargetTemperatureToDefault()
    {
      _model.SetTargetTemperature(
        Props.defaultTargetTemperature,
        StabilizationSequence.Next());
    }

    /// <summary>
    /// Captures a thread-safe snapshot of the current model state.
    /// </summary>
    /// <returns>Immutable state snapshot.</returns>
    public StabilizerStateSnapshot GetSnapshot()
    {
      return _model.GetSnapshot();
    }

    /// <summary>
    /// Initializes component defaults on creation.
    /// </summary>
    public override void Initialize(CompProperties props)
    {
      base.Initialize(props);
      _model.SetTargetTemperature(
        Props.defaultTargetTemperature,
        StabilizationSequence.Next());
    }

    /// <summary>
    /// Persists target temperature, stabilization mode, and sequence state.
    /// </summary>
    public override void PostExposeData()
    {
      base.PostExposeData();
      StabilizerStateSnapshot snap = _model.GetSnapshot();
      float targetTemp = snap.TargetTemperature;
      bool stabEnabled = snap.StabilizationEnabled;
      bool hasUserSet = snap.HasUserSetStabilization;
      long sequence = snap.SequenceNumber;

      Scribe_Values.Look(
        ref targetTemp,
        "targetTemperature",
        Props.defaultTargetTemperature);
      Scribe_Values.Look(ref stabEnabled, "stabilizationEnabled", false);
      Scribe_Values.Look(ref hasUserSet, "hasUserSetStabilization", false);
      Scribe_Values.Look(ref sequence, "stabilizationSequence", 0L);

      if (Scribe.mode == LoadSaveMode.LoadingVars) {
        if (sequence <= 0L) {
          sequence = StabilizationSequence.Next();
        }
        _model.LoadState(targetTemp, stabEnabled, hasUserSet, sequence);
      }
    }

    /// <summary>
    /// Registers with the map tracker and initializes room state upon spawning.
    /// </summary>
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
      base.PostSpawnSetup(respawningAfterLoad);
      _powerTrader = parent.GetComp<CompPowerTrader>();
      _lastRoomId = -1;
      _lastThermalTick = Find.TickManager?.TicksGame ?? 0;
      _isSpawnInitialized = false;

      // Resolve current room before registering so any dirty region rebuild
      // completes for existing units before this unit is tracked.
      Room? indoorRoom = GetCurrentIndoorRoom();
      RoomStabilizationTracker? tracker =
        parent.Map?.GetComponent<RoomStabilizationTracker>();

      if (respawningAfterLoad) {
        if (indoorRoom != null
          && (parent.Map?.regionAndRoomUpdater?.Enabled ?? true)) {
          _lastIndoorRoomId = indoorRoom.ID;
          _awaitingInitialRoomAfterLoad = false;
        } else {
          _lastIndoorRoomId = -1;
          _awaitingInitialRoomAfterLoad = true;
        }
      } else {
        _awaitingInitialRoomAfterLoad = false;
        _model.SetTargetTemperature(
          _model.TargetTemperature,
          StabilizationSequence.Next());
        if (indoorRoom != null) {
          tracker?.SyncNewPlacementInRoom(this, indoorRoom);
          _lastIndoorRoomId = indoorRoom.ID;
        } else {
          _lastIndoorRoomId = -1;
        }
      }

      _isSpawnInitialized = true;
      tracker?.TrackStabilizer(this);
      EvaluateEnvironment(forceImmediate: !respawningAfterLoad);
    }

    /// <summary>
    /// Unregisters from the map tracker when despawned.
    /// </summary>
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
      _isSpawnInitialized = false;
      map?.GetComponent<RoomStabilizationTracker>()?.UntrackStabilizer(this);
      base.PostDeSpawn(map, mode);
    }

    /// <summary>
    /// Reacts immediately to grid power state transitions.
    /// </summary>
    public override void ReceiveCompSignal(string signal)
    {
      base.ReceiveCompSignal(signal);
      if (signal == CompPowerTrader.PowerTurnedOnSignal
        || signal == CompPowerTrader.PowerTurnedOffSignal) {
        EvaluateEnvironment(
          forceImmediate: signal == CompPowerTrader.PowerTurnedOnSignal);
      }
    }

    /// <summary>
    /// Updates state on each game tick and applies thermal behavior.
    /// </summary>
    /// <param name="currentTick">Current game tick count.</param>
    public void OnBuildingTick(int currentTick)
    {
      EvaluateEnvironment(forceImmediate: false);
      if (parent == null || !parent.Spawned || parent.Map == null) {
        return;
      }

      bool researched = IsStabilizationResearchFinished;
      if (_model.IsStabilizationActive(researched)) {
        Room? room = parent.Position.GetRoom(parent.Map);
        parent.Map
          .GetComponent<RoomStabilizationTracker>()
          ?.EnforceRoomTemperature(room);
        _lastThermalTick = currentTick;
        return;
      }

      if (_model.IsIndoors && _model.IsPowered) {
        if (currentTick - _lastThermalTick
          >= TemperatureControlConstants.TicksPerRareTick) {
          _lastThermalTick = currentTick;
          ApplyVanillaThermalTick();
        }
      }
    }

    /// <summary>
    /// Synchronizes research state when research completes.
    /// </summary>
    public void OnResearchStateChanged()
    {
      bool researched = IsStabilizationResearchFinished;
      if (_model.SyncResearchState(researched)) {
        EvaluateEnvironment(forceImmediate: true);
      }
    }

    /// <summary>
    /// Evaluates indoor/room transitions, power draw, texture state, and tracking.
    /// </summary>
    /// <param name="forceImmediate">
    /// If <c>true</c>, forces immediate room temperature enforcement when active.
    /// </param>
    public void EvaluateEnvironment(bool forceImmediate)
    {
      if (parent == null || !parent.Spawned || parent.Map == null) {
        return;
      }

      bool researched = IsStabilizationResearchFinished;
      _model.SyncResearchState(researched);
      _model.SetPowered(_powerTrader == null || _powerTrader.PowerOn);

      Room? room = parent.Position.GetRoom(parent.Map);
      bool indoors = room != null && !room.UsesOutdoorTemperature;
      int roomId = indoors ? room!.ID : -1;

      bool roomChanged = indoors != _lastIsIndoors || roomId != _lastRoomId;
      _lastIsIndoors = indoors;
      _lastRoomId = roomId;

      _model.SetIndoors(indoors);
      if (parent is Building_TempStabilizer building) {
        building.SetDisabledVisual(!indoors);
      }

      UpdatePowerOutput(researched);

      RoomStabilizationTracker? tracker =
        parent.Map.GetComponent<RoomStabilizationTracker>();
      if (tracker != null) {
        tracker.UpdateAllRoomRegistration(this, indoors ? roomId : null);
        bool active = _model.IsStabilizationActive(researched);
        tracker.UpdateRoomRegistration(this, active ? roomId : null);
        if (active && (roomChanged || forceImmediate)) {
          tracker.EnforceRoomTemperature(room);
        }
      }
    }

    /// <summary>
    /// Applies a confirmed target temperature from the UI dialog to this unit
    /// and all other TempStabilizer units sharing the same indoor room.
    /// </summary>
    /// <param name="newTemperature">Clamped target temperature in Celsius.</param>
    public void SetTargetTemperatureFromUI(float newTemperature)
    {
      float clamped = StabilizationCalculator.ClampTemperature(newTemperature);
      Room? indoorRoom = GetCurrentIndoorRoom();
      RoomStabilizationTracker? tracker =
        parent?.Map?.GetComponent<RoomStabilizationTracker>();
      if (indoorRoom != null && tracker != null) {
        tracker.ApplyTargetTemperatureToRoom(indoorRoom, clamped, this);
        return;
      }

      _model.SetTargetTemperature(clamped, StabilizationSequence.Next());
      EvaluateEnvironment(forceImmediate: true);
    }

    /// <summary>
    /// Toggles room temperature stabilization mode from the Gizmo.
    /// </summary>
    public void ToggleStabilizationFromUI()
    {
      bool researched = IsStabilizationResearchFinished;
      if (!researched) {
        return;
      }
      bool next = !_model.StabilizationEnabled;
      _model.SetStabilizationEnabled(
        next,
        researched,
        StabilizationSequence.Next());
      EvaluateEnvironment(forceImmediate: next);
    }

    /// <summary>
    /// Exposes the Set Room Temperature and Room Temperature Stabilization Gizmos.
    /// </summary>
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
      foreach (Gizmo gizmo in base.CompGetGizmosExtra()) {
        yield return gizmo;
      }

      yield return new Command_Action {
        defaultLabel = "TempStabilizer_SetRoomTempLabel".Translate(),
        defaultDesc = "TempStabilizer_SetRoomTempDesc".Translate(),
        icon = SetRoomTempIcon,
        action = OpenSetTemperatureDialog
      };

      bool researched = IsStabilizationResearchFinished;
      var stabilizeToggle = new Command_Toggle {
        defaultLabel = "TempStabilizer_StabilizeLabel".Translate(),
        defaultDesc = "TempStabilizer_StabilizeDesc".Translate(),
        icon = StabilizeRoomTempIcon,
        isActive = () => researched && _model.StabilizationEnabled,
        toggleAction = ToggleStabilizationFromUI
      };

      if (!researched) {
        stabilizeToggle.Disable("TempStabilizer_RequiresResearch".Translate());
      }

      yield return stabilizeToggle;
    }

    /// <summary>
    /// Appends target temperature, stabilization mode, and disabled status.
    /// </summary>
    public override string CompInspectStringExtra()
    {
      var sb = new StringBuilder();
      string baseInspect = base.CompInspectStringExtra();
      if (!string.IsNullOrEmpty(baseInspect)) {
        sb.AppendLine(baseInspect);
      }

      string tempStr = _model.TargetTemperature.ToStringTemperature("F0");
      sb.AppendLine("TempStabilizer_InspectTargetTemp".Translate(tempStr));

      bool modeOn =
        IsStabilizationResearchFinished && _model.StabilizationEnabled;
      string modeLabel =
        (modeOn ? "TempStabilizer_ModeOn" : "TempStabilizer_ModeOff")
          .Translate();
      sb.Append("TempStabilizer_InspectMode".Translate(modeLabel));

      if (!_model.IsIndoors) {
        sb.AppendLine();
        sb.Append("TempStabilizer_InspectDisabledOutdoors".Translate());
      }

      return sb.ToString().TrimEnd();
    }

    private void UpdatePowerOutput(bool researched)
    {
      if (_powerTrader == null) {
        return;
      }
      float watts = _model.GetPowerConsumptionWatts(researched);
      float desiredOutput = watts > 0f ? -watts : 0f;
      if (_powerTrader.PowerOutput != desiredOutput) {
        _powerTrader.PowerOutput = desiredOutput;
      }
    }

    private void ApplyVanillaThermalTick()
    {
      if (parent == null || !parent.Spawned || parent.Map == null) {
        return;
      }
      Room? room = parent.Position.GetRoom(parent.Map);
      if (room == null || room.UsesOutdoorTemperature) {
        return;
      }

      float sinkTemp = parent.Map.mapTemperature.OutdoorTemp;
      float energyLimit = StabilizationCalculator.ComputeVanillaRareTickEnergyLimit(
        room.Temperature,
        _model.TargetTemperature,
        sinkTemp,
        Props.energyPerSecond);
      if (energyLimit == 0f) {
        return;
      }

      float delta = GenTemperature.ControlTemperatureTempChange(
        parent.Position,
        parent.Map,
        energyLimit,
        _model.TargetTemperature);
      if (delta != 0f) {
        room.Temperature += delta;
      }
    }

    private void OpenSetTemperatureDialog()
    {
      var targets = new List<CompTempStabilizer>();
      if (Find.Selector != null) {
        foreach (object selected in Find.Selector.SelectedObjects) {
          if (selected is ThingWithComps thing) {
            CompTempStabilizer? comp = thing.GetComp<CompTempStabilizer>();
            if (comp != null && !targets.Contains(comp)) {
              targets.Add(comp);
            }
          }
        }
      }
      if (!targets.Contains(this)) {
        targets.Insert(0, this);
      }

      Find.WindowStack.Add(new Dialog_SetRoomTemperature(this, targets));
    }
  }
}
