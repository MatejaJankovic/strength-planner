using System.ComponentModel.DataAnnotations;
using System.Reflection;
using StrengthPlanner.Application.DTOs.OneRepMax;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Report G5 (plan start date) and G11 (load accepted up to 9999 kg).</summary>
public class InputBoundsTests
{
    /// <summary>
    /// From 17 December 2026 a year either way is 365 days; the day after that is the zone tolerance, and
    /// the day after the tolerance is the first one refused.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(-365, true)]
    [InlineData(365, true)]
    [InlineData(-366, true)]
    [InlineData(366, true)]
    [InlineData(-367, false)]
    [InlineData(367, false)]
    public void APlan_StartsWithinAYearOfToday(int days, bool allowed)
    {
        var today = new DateTime(2026, 12, 17);

        Assert.Equal(allowed, PlanStartDate.IsAllowed(today.AddDays(days), today));
    }

    /// <summary>
    /// The wizard allows the lifter's own day a year either way (the 29th of February going to the 28th,
    /// as <see cref="DateTime.AddYears"/> does). The server's UTC day can be one day either side of the
    /// lifter's, and it must accept every date the wizard offered.
    /// </summary>
    [Theory]
    [InlineData("2026-12-17")]
    [InlineData("2028-02-29")]
    [InlineData("2028-02-28")]
    [InlineData("2028-03-01")]
    [InlineData("2027-01-01")]
    [InlineData("2026-12-31")]
    public void EveryDateTheWizardOffers_IsAccepted_FromAnyTimeZone(string lifterDay)
    {
        var lifterToday = DateTime.Parse(lifterDay, System.Globalization.CultureInfo.InvariantCulture);

        foreach (var serverOffsetDays in new[] { -1, 0, 1 })
        {
            var serverToday = lifterToday.AddDays(serverOffsetDays);
            Assert.True(PlanStartDate.IsAllowed(lifterToday.AddYears(1), serverToday));
            Assert.True(PlanStartDate.IsAllowed(lifterToday.AddYears(-1), serverToday));
        }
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
