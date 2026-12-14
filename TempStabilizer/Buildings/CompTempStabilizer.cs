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

    private readonly object _runtimeLock = new object();
    private readonly TemperatureControlModel _model = new TemperatureControlModel();
    private CompPowerTrader? _powerTrader;
    private RoomStabilizationTracker? _tracker;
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

    internal int LastIndoorRoomId {
      get {
        lock (_runtimeLock) {
          return _lastIndoorRoomId;
        }
      }
    }

    internal bool AwaitingInitialRoomAfterLoad {
      get {
        lock (_runtimeLock) {
          return _awaitingInitialRoomAfterLoad;
        }
      }
    }

    internal bool IsSpawnInitialized {
      get {
        lock (_runtimeLock) {
          return _isSpawnInitialized;
        }
      }
    }

    internal void SetLastIndoorRoomId(int roomId)
    {
      lock (_runtimeLock) {
        _lastIndoorRoomId = roomId;
        _awaitingInitialRoomAfterLoad = false;
      }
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
    /// Initializes component defaults and bounds from XML properties.
    /// </summary>
    public override void Initialize(CompProperties props)
    {
      base.Initialize(props);
      _model.Configure(Props.ToConfig());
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
      RoomStabilizationTracker? tracker =
        RoomStabilizationTracker.ForMap(parent.Map);
      _tracker = tracker;

      int currentTick = Find.TickManager?.TicksGame ?? 0;
      lock (_runtimeLock) {
        _lastRoomId = -1;
        _lastThermalTick = currentTick;
        _isSpawnInitialized = false;
      }

      // Resolve current room before registering so any dirty region rebuild
      // completes for existing units before this unit is tracked.
      Room? indoorRoom = GetCurrentIndoorRoom();

      if (respawningAfterLoad) {
        if (indoorRoom != null
          && (parent.Map?.regionAndRoomUpdater?.Enabled ?? true)) {
          SetLastIndoorRoomId(indoorRoom.ID);
        } else {
          lock (_runtimeLock) {
            _lastIndoorRoomId = -1;
            _awaitingInitialRoomAfterLoad = true;
          }
        }
      } else {
        _model.SetTargetTemperature(
          _model.TargetTemperature,
          StabilizationSequence.Next());
        if (indoorRoom != null) {
          tracker?.SyncNewPlacementInRoom(this, indoorRoom);
          SetLastIndoorRoomId(indoorRoom.ID);
        } else {
          SetLastIndoorRoomId(-1);
        }
      }

      lock (_runtimeLock) {
        _isSpawnInitialized = true;
      }
      tracker?.TrackStabilizer(this);
      EvaluateEnvironment(forceImmediate: !respawningAfterLoad);
    }

    /// <summary>
    /// Unregisters from the map tracker when despawned.
    /// </summary>
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
      lock (_runtimeLock) {
        _isSpawnInitialized = false;
      }
      RoomStabilizationTracker? tracker =
        _tracker ?? RoomStabilizationTracker.ForMap(map);
      tracker?.UntrackStabilizer(this);
      _tracker = null;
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
      Room? room = EvaluateEnvironmentInternal(
        forceImmediate: false,
        out _,
        out bool isActive,
        out bool isIndoors,
        out bool isPowered);
      if (parent == null || !parent.Spawned || parent.Map == null) {
        return;
      }

      if (isActive) {
        RoomStabilizationTracker? tracker = ResolveTracker();
        tracker?.EnforceRoomTemperature(room);
        lock (_runtimeLock) {
          _lastThermalTick = currentTick;
        }
        return;
      }

      if (isIndoors && isPowered) {
        bool shouldRunThermalTick = false;
        lock (_runtimeLock) {
          if (currentTick < _lastThermalTick) {
            _lastThermalTick = currentTick;
          } else if (currentTick - _lastThermalTick
            >= TemperatureControlConstants.TicksPerRareTick) {
            _lastThermalTick = currentTick;
            shouldRunThermalTick = true;
          }
        }
        if (shouldRunThermalTick) {
          ApplyVanillaThermalTick(room);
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
      _ = EvaluateEnvironmentInternal(
        forceImmediate,
        out _,
        out _,
        out _,
        out _);
    }

    /// <summary>
    /// Applies a confirmed target temperature from the UI dialog to this unit
    /// and all other TempStabilizer units sharing the same indoor room.
    /// </summary>
    /// <param name="newTemperature">Clamped target temperature in Celsius.</param>
    public void SetTargetTemperatureFromUI(float newTemperature)
    {
      float clamped = StabilizationCalculator.ClampTemperature(
        newTemperature,
        Props.minTargetTemperature,
        Props.maxTargetTemperature,
        Props.defaultTargetTemperature);
      Room? indoorRoom = GetCurrentIndoorRoom();
      RoomStabilizationTracker? tracker = ResolveTracker();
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
        isActive = () =>
          IsStabilizationResearchFinished && _model.StabilizationEnabled,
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

      StabilizerStateSnapshot snap = _model.GetSnapshot();
      string tempStr = snap.TargetTemperature.ToStringTemperature("F0");
      sb.AppendLine("TempStabilizer_InspectTargetTemp".Translate(tempStr));

      bool modeOn =
        IsStabilizationResearchFinished && snap.StabilizationEnabled;
      string modeLabel =
        (modeOn ? "TempStabilizer_ModeOn" : "TempStabilizer_ModeOff")
          .Translate();
      sb.Append("TempStabilizer_InspectMode".Translate(modeLabel));

      if (!snap.IsIndoors) {
        sb.AppendLine();
        sb.Append("TempStabilizer_InspectDisabledOutdoors".Translate());
      }

      return sb.ToString().TrimEnd();
    }

    private Room? EvaluateEnvironmentInternal(
      bool forceImmediate,
      out bool researched,
      out bool isActive,
      out bool isIndoors,
      out bool isPowered)
    {
      researched = false;
      isActive = false;
      isIndoors = false;
      isPowered = false;

      if (parent == null || !parent.Spawned || parent.Map == null) {
        return null;
      }

      researched = IsStabilizationResearchFinished;
      isPowered = _powerTrader == null || _powerTrader.PowerOn;
      _model.SyncResearchState(researched);
      _model.SetPowered(isPowered);

      Room? room = parent.Position.GetRoom(parent.Map);
      isIndoors = room != null && !room.UsesOutdoorTemperature;
      int roomId = isIndoors ? room!.ID : -1;

      bool roomChanged;
      lock (_runtimeLock) {
        roomChanged = isIndoors != _lastIsIndoors || roomId != _lastRoomId;
        _lastIsIndoors = isIndoors;
        _lastRoomId = roomId;
      }

      _model.SetIndoors(isIndoors);
      if (parent is Building_TempStabilizer building) {
        building.SetDisabledVisual(!isIndoors);
      }

      UpdatePowerOutput(researched);

      isActive = _model.IsStabilizationActive(researched);
      RoomStabilizationTracker? tracker = ResolveTracker();
      if (tracker != null) {
        tracker.UpdateAllRoomRegistration(this, isIndoors ? roomId : null);
        tracker.UpdateRoomRegistration(this, isActive ? roomId : null);
        if (isActive && (roomChanged || forceImmediate)) {
          tracker.EnforceRoomTemperature(room);
        }
      }

      return room;
    }

    private RoomStabilizationTracker? ResolveTracker()
    {
      RoomStabilizationTracker? tracker = _tracker;
      if (tracker != null) {
        return tracker;
      }
      tracker = RoomStabilizationTracker.ForMap(parent?.Map);
      _tracker = tracker;
      return tracker;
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

    private void ApplyVanillaThermalTick(Room? room)
    {
      if (parent == null
        || !parent.Spawned
        || parent.Map == null
        || room == null
        || room.UsesOutdoorTemperature) {
        return;
      }

      float targetTemp = _model.TargetTemperature;
      float sinkTemp = parent.Map.mapTemperature.OutdoorTemp;
      float energyLimit = StabilizationCalculator.ComputeVanillaRareTickEnergyLimit(
        room.Temperature,
        targetTemp,
        sinkTemp,
        Props.energyPerSecond);
      if (energyLimit == 0f) {
        return;
      }

      float delta = GenTemperature.ControlTemperatureTempChange(
        parent.Position,
        parent.Map,
        energyLimit,
        targetTemp);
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
