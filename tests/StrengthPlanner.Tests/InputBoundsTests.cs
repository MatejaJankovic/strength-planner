using System.ComponentModel.DataAnnotations;
using System.Reflection;
using StrengthPlanner.Application.DTOs.OneRepMax;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Report G5 (plan start date) and G11 (load accepted up to 9999 kg).</summary>
public class InputBoundsTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(-365, true)]
    [InlineData(365, true)]
    [InlineData(-367, false)]
    [InlineData(367, false)]
    public void APlan_StartsWithinAYearOfToday(int days, bool allowed)
    {
        var today = new DateTime(2026, 12, 17);

        Assert.Equal(allowed, PlanStartDate.IsAllowed(today.AddDays(days), today));
    }

    /// <summary>The report's case: the year 0001, which was accepted and shown as "od 1.1.0001.".</summary>
    [Fact]
    public void TheFirstDayOfYearOne_IsRefused()
    {
        Assert.False(PlanStartDate.IsAllowed(DateTime.MinValue, new DateTime(2026, 12, 17)));
    }

    public static TheoryData<PropertyInfo> LoadFields() =>
        new()
        {
            typeof(AddSetLogRequest).GetProperty(nameof(AddSetLogRequest.WeightKg))!,
            typeof(UpdateSetLogRequest).GetProperty(nameof(UpdateSetLogRequest.WeightKg))!,
            typeof(CreateOneRepMaxFromSetRequest).GetProperty(nameof(CreateOneRepMaxFromSetRequest.WeightKg))!,
            typeof(CreateOneRepMaxRequest).GetProperty(nameof(CreateOneRepMaxRequest.ValueKg))!,
        };

    /// <summary>The DTOs carry the limit as a string in an attribute; this keeps them on the constant.</summary>
    [Theory]
    [MemberData(nameof(LoadFields))]
    public void EveryLoadField_IsLimitedToTheSameMaximum(PropertyInfo field)
    {
        var range = field.GetCustomAttribute<RangeAttribute>();

        Assert.NotNull(range);
        Assert.Equal(TrainingConstants.MaxLoadKg, decimal.Parse((string)range.Maximum, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The largest estimate the limits allow (the heaviest load plus the heaviest body, at the most
    /// effective reps an estimate is read from) fits the numeric(6,2) column; 9999 kg did not.
    /// </summary>
    [Fact]
    public void TheLargestEstimate_FitsTheColumn()
    {
        const decimal heaviestBodyKg = 400m;
        var calculator = new E1RmCalculator();

        var largest = calculator.EstimateOneRepMax(
            TrainingConstants.MaxLoadKg + heaviestBodyKg,
            TrainingConstants.EpleyRepCap,
            TrainingConstants.E1RmMaxRir);

        Assert.True(largest < 9999.99m, $"{largest} kg does not fit numeric(6,2)");
        Assert.True(calculator.EstimateOneRepMax(9999m, TrainingConstants.EpleyRepCap, TrainingConstants.E1RmMaxRir) > 9999.99m);
    }
}
