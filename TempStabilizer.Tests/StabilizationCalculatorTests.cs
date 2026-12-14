using TempStabilizer.Core;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class StabilizationCalculatorTests
  {
    [Theory]
    [InlineData(-273f, -273f)]
    [InlineData(2000f, 2000f)]
    [InlineData(21f, 21f)]
    [InlineData(-500f, -273f)]
    [InlineData(3000f, 2000f)]
    [InlineData(float.NegativeInfinity, -273f)]
    [InlineData(float.PositiveInfinity, 2000f)]
    [InlineData(float.NaN, 21f)]
    public void ClampTemperature_Float_ReturnsExpectedBounds(
      float input,
      float expected)
    {
      Assert.Equal(expected, StabilizationCalculator.ClampTemperature(input));
    }

    [Theory]
    [InlineData("21", "21")]
    [InlineData("-273", "-273")]
    [InlineData("abc12-3x", "123")]
    [InlineData("-4a5b", "-45")]
    [InlineData("--10", "-10")]
    [InlineData("", "")]
    public void SanitizeNumericInput_FiltersNonNumericCharacters(
      string raw,
      string expected)
    {
      Assert.Equal(expected, StabilizationCalculator.SanitizeNumericInput(raw));
    }

    [Theory]
    [InlineData("21", 21, 10, 31)]
    [InlineData("21", 21, -10, 11)]
    [InlineData("21", 21, 1, 22)]
    [InlineData("21", 21, -1, 20)]
    [InlineData("-270", 21, -10, -273)]
    [InlineData("1995", 21, 10, 2000)]
    [InlineData("-", 15, 1, 16)]
    [InlineData("", 15, -1, 14)]
    public void ApplyDialogStep_StepsAndClampsProperly(
      string buffer,
      int fallback,
      int delta,
      int expected)
    {
      Assert.Equal(
        expected,
        StabilizationCalculator.ApplyDialogStep(buffer, fallback, delta));
    }

    [Theory]
    [InlineData(false, false, false, 0f)]
    [InlineData(false, true, true, 0f)]
    [InlineData(true, false, false, 50f)]
    [InlineData(true, true, false, 50f)]
    [InlineData(true, false, true, 50f)]
    [InlineData(true, true, true, 1500f)]
    public void ComputePowerConsumptionWatts_MatchesModeAndEnvironment(
      bool isIndoors,
      bool stabilizationEnabled,
      bool researchFinished,
      float expectedWatts)
    {
      Assert.Equal(
        expectedWatts,
        StabilizationCalculator.ComputePowerConsumptionWatts(
          isIndoors,
          stabilizationEnabled,
          researchFinished));
    }

    [Fact]
    public void ComputeVanillaTempDelta_HeatsWithoutOvershoot()
    {
      float delta = StabilizationCalculator.ComputeVanillaTempDelta(
        roomTemp: 19f,
        targetTemp: 21f,
        sinkTemp: 0f,
        roomCellCount: 10);
      Assert.Equal(2f, delta, precision: 3);
    }

    [Fact]
    public void ComputeVanillaTempDelta_CoolsWithoutOvershoot()
    {
      float delta = StabilizationCalculator.ComputeVanillaTempDelta(
        roomTemp: 23f,
        targetTemp: 21f,
        sinkTemp: 23f,
        roomCellCount: 10);
      Assert.Equal(-2f, delta, precision: 3);
    }

    [Fact]
    public void ComputeVanillaTempDelta_AtTarget_ReturnsZero()
    {
      float delta = StabilizationCalculator.ComputeVanillaTempDelta(
        roomTemp: 21f,
        targetTemp: 21f,
        sinkTemp: 35f,
        roomCellCount: 25);
      Assert.Equal(0f, delta);
    }

    [Fact]
    public void ComputeHeaterEfficiency_FallsOffAboveTwentyDegrees()
    {
      Assert.Equal(1f, StabilizationCalculator.ComputeHeaterEfficiency(10f));
      Assert.Equal(0.5f, StabilizationCalculator.ComputeHeaterEfficiency(70f), 3);
      Assert.Equal(0f, StabilizationCalculator.ComputeHeaterEfficiency(120f));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("-", true)]
    [InlineData("0", true)]
    [InlineData("-273", true)]
    [InlineData("2000", true)]
    [InlineData("12-3", false)]
    [InlineData("--1", false)]
    [InlineData("21c", false)]
    public void IsValidPartialNumericInput_ValidatesExpectedPatterns(
      string candidate,
      bool expected)
    {
      Assert.Equal(
        expected,
        StabilizationCalculator.IsValidPartialNumericInput(candidate));
    }

    [Fact]
    public void SanitizeNumericInput_ValidStringReturnsSameInstance_AndLongInputDoesNotOverflow()
    {
      string valid = "-12345";
      Assert.Same(valid, StabilizationCalculator.SanitizeNumericInput(valid));

      string longDirty = new string('a', 1000) + "42" + new string('z', 1000);
      Assert.Equal("42", StabilizationCalculator.SanitizeNumericInput(longDirty));
    }

    [Fact]
    public void CustomBoundsAndPowerProfile_AreRespected()
    {
      Assert.Equal(
        10f,
        StabilizationCalculator.ClampTemperature(0f, 10f, 50f, 25f));
      Assert.Equal(
        50f,
        StabilizationCalculator.ClampTemperature(100f, 10f, 50f, 25f));
      Assert.Equal(
        25f,
        StabilizationCalculator.ClampTemperature(float.NaN, 10f, 50f, 25f));

      Assert.Equal(
        75f,
        StabilizationCalculator.ComputePowerConsumptionWatts(
          true,
          false,
          true,
          75f,
          900f));
      Assert.Equal(
        900f,
        StabilizationCalculator.ComputePowerConsumptionWatts(
          true,
          true,
          true,
          75f,
          900f));
    }
  }
}
