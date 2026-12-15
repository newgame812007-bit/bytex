using Bytex.Indicators.Tests.Support;

namespace Bytex.Indicators.Tests;

// Larry Williams' %R: %R = (HH - close) / (HH - LL) * -100 over `period` bars, from 0 (close on the highest high)
// to -100 (close on the lowest low). A zero range (HH == LL) is reported as the -50 midpoint.
public class WilliamsPercentRTests
{
    [Fact]
    public void Values_match_a_hand_computed_table()
    {
        // period = 3
        // bar   H   L   C    HH  LL   %R
        // 3     11  7   8    12  7    (12-8)/5  * -100 = -80
        // 4     13  10  13   13  7    (13-13)/6 * -100 = 0
        // 5     12  10  10   13  7    (13-10)/6 * -100 = -50
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 11m));

        willr.Update(Make.Bar(high: 11m, low: 7m, close: 8m));
        Check.Close(-80m, willr.Value);

        willr.Update(Make.Bar(high: 13m, low: 10m, close: 13m));
        Check.Close(0m, willr.Value);

        willr.Update(Make.Bar(high: 12m, low: 10m, close: 10m));
        Check.Close(-50m, willr.Value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(14)]
    public void From_the_first_full_window_it_matches_the_naive_reference(int period)
    {
        decimal?[] expected = Reference.WilliamsR(Series.Bars, period);
        WilliamsPercentR willr = new(period);

        for (int i = 0; i < Series.Bars.Length; i++)
        {
            willr.Update(Make.Bar(Series.Bars[i]));
            if (expected[i] is { } value)
            {
                Check.Close(value, willr.Value, because: $"index {i}");
            }
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(14)]
    public void It_is_the_fast_stochastic_percent_K_shifted_down_by_100(int period)
    {
        // Williams defined %R on the same window as Lane's %K, read from the top instead of the bottom.
        WilliamsPercentR willr = new(period);
        Stochastics stoch = new(period, 1);

        for (int i = 0; i < Series.Bars.Length; i++)
        {
            willr.Update(Make.Bar(Series.Bars[i]));
            stoch.Update(Make.Bar(Series.Bars[i]));
            if (willr.IsInitialized)
            {
                Check.Close(stoch.ValueK - 100m, willr.Value, because: $"index {i}");
            }
        }
    }

    [Fact]
    public void Every_value_stays_between_minus_100_and_0()
    {
        WilliamsPercentR willr = new(5);
        foreach (Ohlcv row in Series.Bars)
        {
            willr.Update(Make.Bar(row));
            Assert.InRange(willr.Value, -100m, 0m);
        }
    }

    [Fact]
    public void It_is_initialized_after_exactly_period_bars()
    {
        WilliamsPercentR willr = new(4);
        for (int i = 1; i <= 3; i++)
        {
            willr.Update(Make.Bar(high: 10m + i, low: 9m, close: 10m));
            Assert.True(willr.HasInputs);
            Assert.False(willr.IsInitialized, $"after {i} bars");
        }

        willr.Update(Make.Bar(high: 14m, low: 9m, close: 10m));
        Assert.True(willr.IsInitialized);
    }

    [Fact]
    public void A_close_on_the_high_gives_0_and_a_close_on_the_low_gives_minus_100()
    {
        WilliamsPercentR willr = new(2);
        willr.Update(Make.Bar(high: 10m, low: 5m, close: 7m));

        willr.Update(Make.Bar(high: 12m, low: 6m, close: 12m));
        Assert.Equal(0m, willr.Value);

        willr.Update(Make.Bar(high: 11m, low: 4m, close: 4m));
        Assert.Equal(-100m, willr.Value);
    }

    [Fact]
    public void A_zero_range_gives_the_midpoint_instead_of_dividing_by_zero()
    {
        WilliamsPercentR willr = new(3);
        for (int i = 0; i < 4; i++)
        {
            willr.Update(Make.Bar(high: 100m, low: 100m, close: 100m));
        }

        Assert.Equal(-50m, willr.Value);
    }

    [Fact]
    public void Raw_values_are_treated_as_bars_with_high_low_and_close_equal()
    {
        WilliamsPercentR willr = new(3);
        foreach (decimal v in new[] { 10m, 20m, 15m })
        {
            willr.UpdateRaw(v);
        }

        Assert.Equal(-50m, willr.Value); // (20 - 15) / (20 - 10) * -100
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_period_below_one_is_rejected(int period)
    {
        Assert.Equal("period", Assert.Throws<ArgumentOutOfRangeException>(() => new WilliamsPercentR(period)).ParamName);
    }

    [Fact]
    public void Reset_forgets_the_old_extremes()
    {
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 1000m, low: 1m, close: 500m));
        willr.Update(Make.Bar(high: 1000m, low: 1m, close: 500m));
        willr.Update(Make.Bar(high: 1000m, low: 1m, close: 500m));

        willr.Reset();

        Assert.False(willr.HasInputs);
        Assert.False(willr.IsInitialized);
        Assert.Equal(0m, willr.Value);

        willr.Update(Make.Bar(high: 20m, low: 10m, close: 10m));
        Assert.Equal(-100m, willr.Value); // would be about -99.9 if the old 1..1000 range had survived
        Assert.False(willr.IsInitialized);
    }
}
