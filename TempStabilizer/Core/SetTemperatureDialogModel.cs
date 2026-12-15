using System.Globalization;

namespace TempStabilizer.Core
{
  /// <summary>
  /// Thread-safe pure UI state model for the Set Room Temperature dialog.
  /// Handles numeric buffering, step buttons, reset, and final confirmation.
  /// </summary>
  public sealed class SetTemperatureDialogModel
  {
    private readonly object _syncRoot = new object();
    private readonly int _defaultTemperature;
    private readonly int _minTemperature;
    private readonly int _maxTemperature;
    private int _fallbackTemperature;
    private string _inputBuffer;

    /// <summary>
    /// Initializes the dialog model from an existing building target temperature
    /// using standard temperature bounds.
    /// </summary>
    /// <param name="initialTemperature">Initial target temperature in Celsius.</param>
    public SetTemperatureDialogModel(float initialTemperature)
      : this(initialTemperature, TemperatureControlConfig.Default)
    {
    }

    /// <summary>
    /// Initializes the dialog model from an existing building target temperature
    /// and explicit configuration bounds.
    /// </summary>
    /// <param name="initialTemperature">Initial target temperature in Celsius.</param>
    /// <param name="config">Configured bounds and default reset temperature.</param>
    public SetTemperatureDialogModel(
      float initialTemperature,
      TemperatureControlConfig config)
    {
      int minTemp = (int)MathF.Round(config.MinTargetTemperature);
      int maxTemp = (int)MathF.Round(config.MaxTargetTemperature);
      if (minTemp > maxTemp) {
        (minTemp, maxTemp) = (maxTemp, minTemp);
      }

      _minTemperature = minTemp;
      _maxTemperature = maxTemp;
      _defaultTemperature = StabilizationCalculator.ClampTemperature(
        (int)MathF.Round(config.DefaultTargetTemperature),
        _minTemperature,
        _maxTemperature);

      float clampedInitial = StabilizationCalculator.ClampTemperature(
        initialTemperature,
        _minTemperature,
        _maxTemperature,
        _defaultTemperature);
      _fallbackTemperature = StabilizationCalculator.ClampTemperature(
        (int)MathF.Round(clampedInitial),
        _minTemperature,
        _maxTemperature);
      _inputBuffer = _fallbackTemperature.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gets the current text buffer shown in the numeric input field.
    /// </summary>
    public string InputBuffer {
      get {
        lock (_syncRoot) {
          return _inputBuffer;
        }
      }
    }

    /// <summary>
    /// Gets the current clamped integer temperature represented by the buffer.
    /// </summary>
    public int CurrentTemperature {
      get {
        lock (_syncRoot) {
          return ComputeCurrentTemperatureLocked();
        }
      }
    }

    /// <summary>
    /// Updates the text buffer while rejecting non-numeric characters.
    /// </summary>
    /// <param name="rawText">New text from the GUI text field.</param>
    public void UpdateBuffer(string? rawText)
    {
      string sanitized = StabilizationCalculator.SanitizeNumericInput(rawText);
      bool parsedOk = StabilizationCalculator.TryParseTemperatureInput(
        sanitized,
        out int parsed);

      lock (_syncRoot) {
        _inputBuffer = sanitized;
        if (parsedOk) {
          _fallbackTemperature = StabilizationCalculator.ClampTemperature(
            parsed,
            _minTemperature,
            _maxTemperature);
        }
      }
    }

    /// <summary>
    /// Applies one of the adjustment buttons (-10, -1, +1, +10) and updates the buffer.
    /// </summary>
    /// <param name="delta">Temperature adjustment in degrees Celsius.</param>
    /// <returns>The updated clamped integer temperature.</returns>
    public int ApplyStep(int delta)
    {
      lock (_syncRoot) {
        int next = StabilizationCalculator.ApplyDialogStep(
          _inputBuffer,
          _fallbackTemperature,
          delta,
          _minTemperature,
          _maxTemperature);
        _fallbackTemperature = next;
        _inputBuffer = next.ToString(CultureInfo.InvariantCulture);
        return next;
      }
    }

    /// <summary>
    /// Resets the dialog buffer to the configured default temperature (21C)
    /// without closing the dialog.
    /// </summary>
    /// <returns>The default temperature.</returns>
    public int Reset()
    {
      lock (_syncRoot) {
        _fallbackTemperature = _defaultTemperature;
        _inputBuffer = _defaultTemperature.ToString(CultureInfo.InvariantCulture);
        return _defaultTemperature;
      }
    }

    /// <summary>
    /// Confirms and clamps the current value for committing on Apply.
    /// </summary>
    /// <returns>Clamped target temperature in the configured range.</returns>
    public float Confirm()
    {
      lock (_syncRoot) {
        int clamped = ComputeCurrentTemperatureLocked();
        _fallbackTemperature = clamped;
        _inputBuffer = clamped.ToString(CultureInfo.InvariantCulture);
        return clamped;
      }
    }

    private int ComputeCurrentTemperatureLocked()
    {
      return StabilizationCalculator.TryParseTemperatureInput(
        _inputBuffer,
        out int parsed)
        ? StabilizationCalculator.ClampTemperature(
          parsed,
          _minTemperature,
          _maxTemperature)
        : _fallbackTemperature;
    }
  }
}
