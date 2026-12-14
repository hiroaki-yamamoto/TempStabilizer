using TempStabilizer.Core;
using Verse;

namespace TempStabilizer.Buildings
{
  /// <summary>
  /// XML-configurable properties for <see cref="CompTempStabilizer"/>.
  /// </summary>
  public sealed class CompProperties_TempStabilizer : CompProperties
  {
    /// <summary>
    /// Default target temperature in degrees Celsius.
    /// </summary>
    public float defaultTargetTemperature =
      TemperatureControlConstants.DefaultTargetTemperature;

    /// <summary>
    /// Minimum allowed target temperature in degrees Celsius.
    /// </summary>
    public float minTargetTemperature =
      TemperatureControlConstants.MinTargetTemperature;

    /// <summary>
    /// Maximum allowed target temperature in degrees Celsius.
    /// </summary>
    public float maxTargetTemperature =
      TemperatureControlConstants.MaxTargetTemperature;

    /// <summary>
    /// Power consumption in watts when stabilization mode is OFF.
    /// </summary>
    public float basePowerConsumption =
      TemperatureControlConstants.BasePowerConsumption;

    /// <summary>
    /// Power consumption in watts when stabilization mode is ON.
    /// </summary>
    public float stabilizationPowerConsumption =
      TemperatureControlConstants.StabilizationPowerConsumption;

    /// <summary>
    /// Vanilla-equivalent energy output per second in standard HVAC mode.
    /// </summary>
    public float energyPerSecond =
      TemperatureControlConstants.VanillaEnergyPerSecond;

    /// <summary>
    /// Texture path used when the unit is disabled (e.g., outdoors).
    /// </summary>
    public string disabledTexPath = string.Empty;

    /// <summary>
    /// Initializes properties and binds <see cref="CompTempStabilizer"/>.
    /// </summary>
    public CompProperties_TempStabilizer()
    {
      compClass = typeof(CompTempStabilizer);
    }

    /// <summary>
    /// Creates an immutable domain configuration snapshot from these XML properties.
    /// </summary>
    /// <returns>An immutable <see cref="TemperatureControlConfig"/> instance.</returns>
    public TemperatureControlConfig ToConfig()
    {
      return new TemperatureControlConfig(
        defaultTargetTemperature,
        minTargetTemperature,
        maxTargetTemperature,
        basePowerConsumption,
        stabilizationPowerConsumption);
    }
  }
}
