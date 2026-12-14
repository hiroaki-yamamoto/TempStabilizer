namespace TempStabilizer.Core
{
  /// <summary>
  /// Generates monotonically increasing sequence numbers in a thread-safe manner
  /// for deterministic multi-stabilizer conflict resolution.
  /// </summary>
  public static class StabilizationSequence
  {
    private static long _current;

    /// <summary>
    /// Returns the next strictly increasing sequence number.
    /// </summary>
    /// <returns>A unique positive sequence identifier.</returns>
    public static long Next()
    {
      return Interlocked.Increment(ref _current);
    }

    /// <summary>
    /// Advances the internal counter so future sequence numbers stay above
    /// loaded save-game sequence values.
    /// </summary>
    /// <param name="observedSequence">A sequence number loaded from persistence.</param>
    public static void Observe(long observedSequence)
    {
      while (true) {
        long current = Volatile.Read(ref _current);
        if (observedSequence <= current) {
          return;
        }
        if (Interlocked.CompareExchange(
            ref _current,
            observedSequence,
            current) == current) {
          return;
        }
      }
    }
  }

  /// <summary>
  /// Thread-safe state model representing a single TempStabilizer unit.
  /// </summary>
  public sealed class TemperatureControlModel
  {
    private readonly object _syncRoot = new object();
    private float _targetTemperature;
    private bool _stabilizationEnabled;
    private bool _hasUserSetStabilization;
    private bool _isIndoors;
    private bool _isPowered;
    private long _sequenceNumber;

    /// <summary>
    /// Initializes a new instance with default target temperature (21C).
    /// </summary>
    /// <param name="initialSequence">Optional initial sequence number.</param>
    public TemperatureControlModel(long initialSequence = 0)
    {
      _targetTemperature = TemperatureControlConstants.DefaultTargetTemperature;
      _sequenceNumber = initialSequence;
    }

    /// <summary>
    /// Gets the clamped target temperature in degrees Celsius.
    /// </summary>
    public float TargetTemperature {
      get {
        lock (_syncRoot) {
          return _targetTemperature;
        }
      }
    }

    /// <summary>
    /// Gets whether stabilization mode is enabled by default or by user choice.
    /// </summary>
    public bool StabilizationEnabled {
      get {
        lock (_syncRoot) {
          return _stabilizationEnabled;
        }
      }
    }

    /// <summary>
    /// Gets whether the user has explicitly toggled stabilization mode.
    /// </summary>
    public bool HasUserSetStabilization {
      get {
        lock (_syncRoot) {
          return _hasUserSetStabilization;
        }
      }
    }

    /// <summary>
    /// Gets whether the unit is currently located in an indoor room.
    /// </summary>
    public bool IsIndoors {
      get {
        lock (_syncRoot) {
          return _isIndoors;
        }
      }
    }

    /// <summary>
    /// Gets whether the unit currently receives grid power.
    /// </summary>
    public bool IsPowered {
      get {
        lock (_syncRoot) {
          return _isPowered;
        }
      }
    }

    /// <summary>
    /// Gets the monotonic sequence number used for room conflict resolution.
    /// </summary>
    public long SequenceNumber {
      get {
        lock (_syncRoot) {
          return _sequenceNumber;
        }
      }
    }

    /// <summary>
    /// Updates the target temperature (clamped to [-273, 2000]) and sequence.
    /// </summary>
    /// <param name="temperature">New target temperature in degrees Celsius.</param>
    /// <param name="sequenceNumber">Monotonic sequence number for tie-breaking.</param>
    public void SetTargetTemperature(float temperature, long sequenceNumber)
    {
      float clamped = StabilizationCalculator.ClampTemperature(temperature);
      lock (_syncRoot) {
        _targetTemperature = clamped;
        _sequenceNumber = sequenceNumber;
      }
    }

    /// <summary>
    /// Synchronizes stabilization state with whether the stabilization research
    /// project has been completed.
    /// </summary>
    /// <param name="researchFinished">Whether Temperature Stabilization is researched.</param>
    /// <returns><c>true</c> if <see cref="StabilizationEnabled"/> changed.</returns>
    public bool SyncResearchState(bool researchFinished)
    {
      lock (_syncRoot) {
        if (!researchFinished) {
          if (_stabilizationEnabled) {
            _stabilizationEnabled = false;
            return true;
          }
          return false;
        }

        if (!_hasUserSetStabilization && !_stabilizationEnabled) {
          _stabilizationEnabled = true;
          return true;
        }
        return false;
      }
    }

    /// <summary>
    /// Explicitly sets stabilization mode from user interaction.
    /// </summary>
    /// <param name="enabled">Desired stabilization state.</param>
    /// <param name="researchFinished">Whether stabilization research is finished.</param>
    /// <param name="sequenceNumber">Monotonic sequence number when toggled.</param>
    /// <returns><c>true</c> if the state changed.</returns>
    public bool SetStabilizationEnabled(
      bool enabled,
      bool researchFinished,
      long sequenceNumber)
    {
      lock (_syncRoot) {
        if (!researchFinished) {
          _stabilizationEnabled = false;
          return false;
        }
        bool changed = _stabilizationEnabled != enabled;
        _stabilizationEnabled = enabled;
        _hasUserSetStabilization = true;
        _sequenceNumber = sequenceNumber;
        return changed;
      }
    }

    /// <summary>
    /// Updates indoor occupancy state.
    /// </summary>
    /// <param name="isIndoors">Whether the building cell belongs to an indoor room.</param>
    public void SetIndoors(bool isIndoors)
    {
      lock (_syncRoot) {
        _isIndoors = isIndoors;
      }
    }

    /// <summary>
    /// Updates power availability state.
    /// </summary>
    /// <param name="isPowered">Whether grid power is available.</param>
    public void SetPowered(bool isPowered)
    {
      lock (_syncRoot) {
        _isPowered = isPowered;
      }
    }

    /// <summary>
    /// Restores persisted values during RimWorld save-game loading.
    /// </summary>
    /// <param name="targetTemperature">Saved target temperature.</param>
    /// <param name="stabilizationEnabled">Saved stabilization toggle state.</param>
    /// <param name="hasUserSetStabilization">Whether user explicitly toggled it.</param>
    /// <param name="sequenceNumber">Saved sequence number.</param>
    public void LoadState(
      float targetTemperature,
      bool stabilizationEnabled,
      bool hasUserSetStabilization,
      long sequenceNumber)
    {
      float clamped = StabilizationCalculator.ClampTemperature(targetTemperature);
      StabilizationSequence.Observe(sequenceNumber);
      lock (_syncRoot) {
        _targetTemperature = clamped;
        _stabilizationEnabled = stabilizationEnabled;
        _hasUserSetStabilization = hasUserSetStabilization;
        _sequenceNumber = sequenceNumber;
      }
    }

    /// <summary>
    /// Returns whether this unit is actively holding room temperature constant.
    /// </summary>
    /// <param name="researchFinished">Whether stabilization research is completed.</param>
    /// <returns><c>true</c> when indoors, powered, researched, and stabilization ON.</returns>
    public bool IsStabilizationActive(bool researchFinished)
    {
      lock (_syncRoot) {
        return _isIndoors
          && _isPowered
          && researchFinished
          && _stabilizationEnabled;
      }
    }

    /// <summary>
    /// Returns the required power draw in watts for the current state.
    /// </summary>
    /// <param name="researchFinished">Whether stabilization research is completed.</param>
    /// <returns>0W when outdoors, 1500W when stabilizing, or 50W otherwise.</returns>
    public float GetPowerConsumptionWatts(bool researchFinished)
    {
      lock (_syncRoot) {
        return StabilizationCalculator.ComputePowerConsumptionWatts(
          _isIndoors,
          _stabilizationEnabled,
          researchFinished);
      }
    }

    /// <summary>
    /// Captures an immutable snapshot of the current model values.
    /// </summary>
    /// <returns>A thread-safe snapshot struct.</returns>
    public StabilizerStateSnapshot GetSnapshot()
    {
      lock (_syncRoot) {
        return new StabilizerStateSnapshot(
          _targetTemperature,
          _stabilizationEnabled,
          _hasUserSetStabilization,
          _isIndoors,
          _isPowered,
          _sequenceNumber);
      }
    }
  }

  /// <summary>
  /// Immutable snapshot of a <see cref="TemperatureControlModel"/>.
  /// </summary>
  public readonly record struct StabilizerStateSnapshot(
    float TargetTemperature,
    bool StabilizationEnabled,
    bool HasUserSetStabilization,
    bool IsIndoors,
    bool IsPowered,
    long SequenceNumber);
}
