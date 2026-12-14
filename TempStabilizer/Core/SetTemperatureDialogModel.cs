using System.Globalization;

namespace TempStabilizer.Core
{
  /// <summary>
  /// Pure UI state model for the Set Room Temperature dialog.
  /// Handles numeric buffering, step buttons, reset, and final confirmation.
  /// </summary>
  public sealed class SetTemperatureDialogModel
  {
    private int _fallbackTemperature;
    private string _inputBuffer;

    /// <summary>
    /// Initializes the dialog model from an existing building target temperature.
    /// </summary>
    /// <param name="initialTemperature">Initial target temperature in Celsius.</param>
    public SetTemperatureDialogModel(float initialTemperature)
    {
      _fallbackTemperature = StabilizationCalculator.ClampTemperature(
        (int)MathF.Round(
          StabilizationCalculator.ClampTemperature(initialTemperature)));
      _inputBuffer = _fallbackTemperature.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gets the current text buffer shown in the numeric input field.
    /// </summary>
    public string InputBuffer => _inputBuffer;

    /// <summary>
    /// Gets the current clamped integer temperature represented by the buffer.
    /// </summary>
    public int CurrentTemperature =>
      StabilizationCalculator.TryParseTemperatureInput(
        _inputBuffer,
        out int parsed)
        ? StabilizationCalculator.ClampTemperature(parsed)
        : _fallbackTemperature;

    /// <summary>
    /// Updates the text buffer while rejecting non-numeric characters.
    /// </summary>
    /// <param name="rawText">New text from the GUI text field.</param>
    public void UpdateBuffer(string? rawText)
    {
      string sanitized = StabilizationCalculator.SanitizeNumericInput(rawText);
      _inputBuffer = sanitized;
      if (StabilizationCalculator.TryParseTemperatureInput(
          sanitized,
          out int parsed)) {
        _fallbackTemperature = StabilizationCalculator.ClampTemperature(parsed);
      }
    }

    /// <summary>
    /// Applies one of the adjustment buttons (-10, -1, +1, +10) and updates the buffer.
    /// </summary>
    /// <param name="delta">Temperature adjustment in degrees Celsius.</param>
    /// <returns>The updated clamped integer temperature.</returns>
    public int ApplyStep(int delta)
    {
      int next = StabilizationCalculator.ApplyDialogStep(
        _inputBuffer,
        _fallbackTemperature,
        delta);
      _fallbackTemperature = next;
      _inputBuffer = next.ToString(CultureInfo.InvariantCulture);
      return next;
    }

    /// <summary>
    /// Resets the dialog buffer to the vanilla default temperature (21C)
    /// without closing the dialog.
    /// </summary>
    /// <returns>The default temperature (21).</returns>
    public int Reset()
    {
      int defaultTemp =
        (int)TemperatureControlConstants.DefaultTargetTemperature;
      _fallbackTemperature = defaultTemp;
      _inputBuffer = defaultTemp.ToString(CultureInfo.InvariantCulture);
      return defaultTemp;
    }

    /// <summary>
    /// Confirms and clamps the current value for committing on Close.
    /// </summary>
    /// <returns>Clamped target temperature in [-273, 2000].</returns>
    public float Confirm()
    {
      int clamped = CurrentTemperature;
      _fallbackTemperature = clamped;
      _inputBuffer = clamped.ToString(CultureInfo.InvariantCulture);
      return clamped;
    }
  }
}
