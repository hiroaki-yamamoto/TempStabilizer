using System.Globalization;

namespace TempStabilizer.Core
{
  /// <summary>
  /// Pure, thread-safe calculation helpers for temperature clamping,
  /// power draw, dialog stepping, and vanilla-rate thermal deltas.
  /// </summary>
  public static class StabilizationCalculator
  {
    /// <summary>
    /// Clamps a target temperature into the valid [-273, 2000] Celsius range.
    /// </summary>
    /// <param name="value">Input temperature in degrees Celsius.</param>
    /// <returns>
    /// Clamped temperature, or <see cref="TemperatureControlConstants.DefaultTargetTemperature"/>
    /// if <paramref name="value"/> is NaN.
    /// </returns>
    public static float ClampTemperature(float value)
    {
      if (float.IsNaN(value)) {
        return TemperatureControlConstants.DefaultTargetTemperature;
      }
      if (value < TemperatureControlConstants.MinTargetTemperature) {
        return TemperatureControlConstants.MinTargetTemperature;
      }
      if (value > TemperatureControlConstants.MaxTargetTemperature) {
        return TemperatureControlConstants.MaxTargetTemperature;
      }
      return value;
    }

    /// <summary>
    /// Clamps an integer target temperature into [-273, 2000].
    /// </summary>
    /// <param name="value">Integer temperature in degrees Celsius.</param>
    /// <returns>Clamped integer temperature.</returns>
    public static int ClampTemperature(int value)
    {
      if (value < (int)TemperatureControlConstants.MinTargetTemperature) {
        return (int)TemperatureControlConstants.MinTargetTemperature;
      }
      if (value > (int)TemperatureControlConstants.MaxTargetTemperature) {
        return (int)TemperatureControlConstants.MaxTargetTemperature;
      }
      return value;
    }

    /// <summary>
    /// Parses a numeric dialog input string into an integer temperature.
    /// </summary>
    /// <param name="input">Raw user input text.</param>
    /// <param name="parsedValue">Parsed integer value when successful.</param>
    /// <returns><c>true</c> if <paramref name="input"/> represents a valid integer.</returns>
    public static bool TryParseTemperatureInput(string? input, out int parsedValue)
    {
      if (string.IsNullOrWhiteSpace(input)) {
        parsedValue = 0;
        return false;
      }
      return int.TryParse(
        input.Trim(),
        NumberStyles.AllowLeadingSign,
        CultureInfo.InvariantCulture,
        out parsedValue);
    }

    /// <summary>
    /// Checks whether a string is valid while actively typing in the numeric field.
    /// </summary>
    /// <param name="candidate">Candidate text string.</param>
    /// <returns><c>true</c> if empty, "-", or a valid signed integer string.</returns>
    public static bool IsValidPartialNumericInput(string? candidate)
    {
      if (string.IsNullOrEmpty(candidate)) {
        return true;
      }
      if (candidate == "-") {
        return true;
      }
      int start = candidate[0] == '-' ? 1 : 0;
      if (start == 1 && candidate.Length == 1) {
        return true;
      }
      for (int i = start; i < candidate.Length; i++) {
        if (candidate[i] < '0' || candidate[i] > '9') {
          return false;
        }
      }
      return true;
    }

    /// <summary>
    /// Filters an arbitrary string down to valid integer characters.
    /// </summary>
    /// <param name="raw">Raw input text.</param>
    /// <returns>Sanitized numeric string containing only optional '-' and digits.</returns>
    public static string SanitizeNumericInput(string? raw)
    {
      if (string.IsNullOrEmpty(raw)) {
        return string.Empty;
      }
      Span<char> buffer = stackalloc char[raw.Length];
      int count = 0;
      for (int i = 0; i < raw.Length; i++) {
        char ch = raw[i];
        if (ch == '-' && count == 0) {
          buffer[count++] = ch;
        } else if (ch >= '0' && ch <= '9') {
          buffer[count++] = ch;
        }
      }
      return new string(buffer.Slice(0, count));
    }

    /// <summary>
    /// Applies a step delta (-10, -1, +1, +10) to the dialog buffer and clamps.
    /// </summary>
    /// <param name="currentBuffer">Current text buffer in the dialog.</param>
    /// <param name="fallbackValue">Fallback value if buffer is incomplete.</param>
    /// <param name="delta">Delta to apply.</param>
    /// <returns>Clamped integer result.</returns>
    public static int ApplyDialogStep(
      string? currentBuffer,
      int fallbackValue,
      int delta)
    {
      int baseValue = TryParseTemperatureInput(currentBuffer, out int parsed)
        ? parsed
        : ClampTemperature(fallbackValue);
      long sum = (long)baseValue + delta;
      if (sum < (long)TemperatureControlConstants.MinTargetTemperature) {
        return (int)TemperatureControlConstants.MinTargetTemperature;
      }
      if (sum > (long)TemperatureControlConstants.MaxTargetTemperature) {
        return (int)TemperatureControlConstants.MaxTargetTemperature;
      }
      return (int)sum;
    }

    /// <summary>
    /// Computes power consumption in watts given environmental and research state.
    /// </summary>
    /// <param name="isIndoors">Whether the unit is currently indoors.</param>
    /// <param name="stabilizationEnabled">Whether stabilization toggle is ON.</param>
    /// <param name="researchFinished">Whether stabilization research is completed.</param>
    /// <returns>Power consumption in watts (0, 50, or 1500).</returns>
    public static float ComputePowerConsumptionWatts(
      bool isIndoors,
      bool stabilizationEnabled,
      bool researchFinished)
    {
      if (!isIndoors) {
        return 0f;
      }
      if (researchFinished && stabilizationEnabled) {
        return TemperatureControlConstants.StabilizationPowerConsumption;
      }
      return TemperatureControlConstants.BasePowerConsumption;
    }

    /// <summary>
    /// Computes vanilla heater efficiency at the specified room temperature.
    /// </summary>
    /// <param name="roomTemp">Current room temperature in degrees Celsius.</param>
    /// <returns>Efficiency factor in [0, 1].</returns>
    public static float ComputeHeaterEfficiency(float roomTemp)
    {
      if (roomTemp < TemperatureControlConstants.HeaterFalloffStartTemp) {
        return 1f;
      }
      float maxTemp = TemperatureControlConstants.HeaterFalloffStartTemp
        + TemperatureControlConstants.HeaterEfficiencyFalloffSpan;
      if (roomTemp >= maxTemp) {
        return 0f;
      }
      return (maxTemp - roomTemp)
        / TemperatureControlConstants.HeaterEfficiencyFalloffSpan;
    }

    /// <summary>
    /// Computes vanilla cooler efficiency given room and heat-sink temperatures.
    /// </summary>
    /// <param name="roomTemp">Current room temperature in degrees Celsius.</param>
    /// <param name="sinkTemp">Reference outdoor/sink temperature in degrees Celsius.</param>
    /// <returns>Efficiency factor in [0, 1].</returns>
    public static float ComputeCoolerEfficiency(float roomTemp, float sinkTemp)
    {
      float diff = sinkTemp - roomTemp;
      if (diff <= 0f) {
        return 1f;
      }
      float efficiency =
        1f - diff * TemperatureControlConstants.CoolerEfficiencyLossPerDegree;
      return efficiency < 0f ? 0f : efficiency;
    }

    /// <summary>
    /// Computes the signed energy limit for one rare tick in vanilla-rate mode.
    /// </summary>
    /// <param name="roomTemp">Current room temperature.</param>
    /// <param name="targetTemp">Configured target temperature.</param>
    /// <param name="sinkTemp">Reference outdoor temperature for cooler efficiency.</param>
    /// <param name="energyPerSecond">Base energy rate per second (default 21).</param>
    /// <returns>Signed energy limit for <c>GenTemperature.ControlTemperatureTempChange</c>.</returns>
    public static float ComputeVanillaRareTickEnergyLimit(
      float roomTemp,
      float targetTemp,
      float sinkTemp,
      float energyPerSecond = TemperatureControlConstants.VanillaEnergyPerSecond)
    {
      float clampedTarget = ClampTemperature(targetTemp);
      if (roomTemp < clampedTarget) {
        float efficiency = ComputeHeaterEfficiency(roomTemp);
        return energyPerSecond
          * TemperatureControlConstants.SecondsPerRareTick
          * efficiency;
      }
      if (roomTemp > clampedTarget) {
        float efficiency = ComputeCoolerEfficiency(roomTemp, sinkTemp);
        return -energyPerSecond
          * TemperatureControlConstants.SecondsPerRareTick
          * efficiency;
      }
      return 0f;
    }

    /// <summary>
    /// Pure approximation of RimWorld's <c>ControlTemperatureTempChange</c>
    /// for unit verification without the RimWorld runtime.
    /// </summary>
    /// <param name="roomTemp">Current room temperature.</param>
    /// <param name="targetTemp">Target temperature.</param>
    /// <param name="sinkTemp">Outdoor/sink temperature.</param>
    /// <param name="roomCellCount">Number of cells in the room (minimum 1).</param>
    /// <param name="energyPerSecond">Base energy rate per second.</param>
    /// <returns>Clamped temperature delta that never overshoots <paramref name="targetTemp"/>.</returns>
    public static float ComputeVanillaTempDelta(
      float roomTemp,
      float targetTemp,
      float sinkTemp,
      int roomCellCount,
      float energyPerSecond = TemperatureControlConstants.VanillaEnergyPerSecond)
    {
      float energyLimit = ComputeVanillaRareTickEnergyLimit(
        roomTemp,
        targetTemp,
        sinkTemp,
        energyPerSecond);
      if (energyLimit == 0f) {
        return 0f;
      }
      int safeCells = roomCellCount < 1 ? 1 : roomCellCount;
      float rawDelta = energyLimit / safeCells;
      float clampedTarget = ClampTemperature(targetTemp);
      if (energyLimit > 0f) {
        float maxDelta = clampedTarget - roomTemp;
        return rawDelta > maxDelta ? maxDelta : rawDelta;
      }
      float minDelta = clampedTarget - roomTemp;
      return rawDelta < minDelta ? minDelta : rawDelta;
    }
  }
}
