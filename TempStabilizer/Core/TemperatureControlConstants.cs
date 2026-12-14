namespace TempStabilizer.Core
{
  /// <summary>
  /// Centralizes domain constants and balance values for temperature control.
  /// </summary>
  public static class TemperatureControlConstants
  {
    /// <summary>
    /// Default target temperature in degrees Celsius, matching vanilla HVAC.
    /// </summary>
    public const float DefaultTargetTemperature = 21f;

    /// <summary>
    /// Minimum allowed target temperature in degrees Celsius (absolute zero).
    /// </summary>
    public const float MinTargetTemperature = -273f;

    /// <summary>
    /// Maximum allowed target temperature in degrees Celsius.
    /// </summary>
    public const float MaxTargetTemperature = 2000f;

    /// <summary>
    /// Power draw in watts when stabilization mode is OFF and indoors.
    /// </summary>
    public const float BasePowerConsumption = 50f;

    /// <summary>
    /// Power draw in watts when stabilization mode is ON and indoors.
    /// </summary>
    public const float StabilizationPowerConsumption = 1500f;

    /// <summary>
    /// Vanilla thermal energy rate per second for standard heater/cooler mode.
    /// </summary>
    public const float VanillaEnergyPerSecond = 21f;

    /// <summary>
    /// Temperature span above 20C over which vanilla heater efficiency falls off.
    /// </summary>
    public const float HeaterEfficiencyFalloffSpan = 100f;

    /// <summary>
    /// Ambient temperature at which vanilla heater efficiency starts dropping.
    /// </summary>
    public const float HeaterFalloffStartTemp = 20f;

    /// <summary>
    /// Vanilla cooler efficiency loss per degree above room temperature.
    /// </summary>
    public const float CoolerEfficiencyLossPerDegree = 0.0076923077f;

    /// <summary>
    /// Number of game ticks per rare tick (250 ticks).
    /// </summary>
    public const int TicksPerRareTick = 250;

    /// <summary>
    /// Seconds per rare tick (250 / 60 = 4.1666665f).
    /// </summary>
    public const float SecondsPerRareTick = 250f / 60f;
  }
}
