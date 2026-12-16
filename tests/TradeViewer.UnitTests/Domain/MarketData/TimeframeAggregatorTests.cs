using TradeViewer.Domain.MarketData;

namespace TradeViewer.UnitTests.Domain.MarketData;

/// <summary>MD8: the current candle of a timeframe, built from closed candles of the smallest one.</summary>
public class TimeframeAggregatorTests
{
    private static readonly long Hour14 = Seconds("2026-11-04T14:00:00Z");
    private static readonly long Hour15 = Seconds("2026-11-04T15:00:00Z");

    [Fact]
    public void The_current_candle_takes_open_of_the_first_high_and_low_over_all_close_of_the_last_and_the_sum_of_the_volume()
    {
        var small = new[]
        {
            new Candle(Hour15, 100, 104, 99, 103, 10),
            new Candle(Hour15 + 900, 103, 110, 102, 108, 20),
            new Candle(Hour15 + 1800, 108, 109, 95, 96, 5.5)
        };

        var current = TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour14, small);

        Assert.Equal(new Candle(Hour15, 100, 110, 95, 96, 35.5), current);
    }

    [Fact]
    public void Small_candles_before_the_current_period_are_not_part_of_it()
    {
        var small = new[]
        {
            new Candle(Hour14 + 2700, 1, 500, 0.5, 2, 1000), // 14:45, belongs to the closed hour
            new Candle(Hour15, 100, 104, 99, 103, 10)
        };

        var current = TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour14, small);

        Assert.Equal(new Candle(Hour15, 100, 104, 99, 103, 10), current);
    }

    [Fact]
    public void There_is_no_current_candle_once_the_Downloader_delivered_the_candle_of_the_period()
    {
        var small = new[] { new Candle(Hour15, 100, 104, 99, 103, 10), new Candle(Hour15 + 2700, 103, 105, 101, 104, 10) };

        Assert.Null(TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour15, small));
        Assert.Null(TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour15 + 3600, small));
    }

    [Fact]
    public void Without_small_candles_there_is_no_current_candle()
    {
        Assert.Null(TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour14, Array.Empty<Candle>()));
    }

    [Fact]
    public void A_period_the_Downloader_has_not_delivered_is_not_invented_only_the_newest_one_is_built()
    {
        // The 1h candle of 14:00 is late: 15m candles of 14:xx and 15:xx exist, the last closed hour is 13:00.
        var small = new[]
        {
            new Candle(Hour14, 50, 60, 40, 55, 1),
            new Candle(Hour14 + 2700, 55, 58, 50, 57, 1),
            new Candle(Hour15, 100, 104, 99, 103, 10)
        };

        var current = TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour14 - 3600, small);

        Assert.Equal(new Candle(Hour15, 100, 104, 99, 103, 10), current);
    }

    [Fact]
    public void A_missing_small_candle_leaves_the_current_candle_incomplete_but_present()
    {
        var small = new[] { new Candle(Hour15 + 900, 103, 110, 102, 108, 20) }; // 15:00 is missing

        var current = TimeframeAggregator.CurrentCandle(Timeframe.H1, Hour14, small);

        Assert.Equal(new Candle(Hour15, 103, 110, 102, 108, 20), current);
    }

    [Fact]
    public void Without_any_closed_candle_the_current_one_is_still_built()
    {
        var small = new[] { new Candle(Hour15, 100, 104, 99, 103, 10) };

        Assert.Equal(new Candle(Hour15, 100, 104, 99, 103, 10), TimeframeAggregator.CurrentCandle(Timeframe.H1, null, small));
    }

    [Theory]
    [InlineData(Timeframe.H4, "2026-11-04T12:00:00Z")]
    [InlineData(Timeframe.D1, "2026-11-04T00:00:00Z")]
    [InlineData(Timeframe.W1, "2026-11-02T00:00:00Z")]
    public void The_current_candle_opens_where_the_timeframe_cuts_its_periods(Timeframe timeframe, string open)
    {
        var small = new[] { new Candle(Hour15, 100, 104, 99, 103, 10), new Candle(Hour15 + 900, 103, 105, 101, 104, 10) };

        var current = TimeframeAggregator.CurrentCandle(timeframe, null, small);

        Assert.Equal(Seconds(open), current!.Value.Time);
        Assert.Equal(20, current.Value.Volume);
    }

    [Fact]
    public void The_current_hour_of_a_stock_counts_from_the_session_open()
    {
        // AAPL on 2026-01-15: the session opens 14:30 UTC, so the hours are 14:30, 15:30, ...
        var periods = CandlePeriods.Exchange("America/New_York", "09:30", "16:00");
        var small = new[]
        {
            new Candle(Seconds("2026-01-15T15:15:00Z"), 100, 101, 99, 100, 7), // belongs to the 14:30 hour
            new Candle(Seconds("2026-01-15T15:30:00Z"), 100, 104, 99, 103, 10),
            new Candle(Seconds("2026-01-15T15:45:00Z"), 103, 105, 98, 104, 20)
        };

        var current = TimeframeAggregator.CurrentCandle(Timeframe.H1, Seconds("2026-01-15T14:30:00Z"), small, periods);

        Assert.Equal(new Candle(Seconds("2026-01-15T15:30:00Z"), 100, 105, 98, 104, 30), current);
    }

    [Fact]
    public void The_current_day_of_a_stock_is_labelled_with_its_trading_date_and_ends_when_the_Downloader_delivers_it()
    {
        var periods = CandlePeriods.Exchange("Europe/Berlin", "09:00", "17:30");
        var today = Seconds("2026-12-15T00:00:00Z");
        var small = new[]
        {
            new Candle(Seconds("2026-12-15T08:00:00Z"), 180, 182, 179, 181, 1000),
            new Candle(Seconds("2026-12-15T16:15:00Z"), 181, 184, 181, 183.42, 2000)
        };

        Assert.Equal(new Candle(today, 180, 184, 179, 183.42, 3000),
            TimeframeAggregator.CurrentCandle(Timeframe.D1, Seconds("2026-12-14T00:00:00Z"), small, periods));
        Assert.Null(TimeframeAggregator.CurrentCandle(Timeframe.D1, today, small, periods));
    }

    [Fact]
    public void The_current_week_of_a_stock_is_built_from_its_daily_candles()
    {
        // Monday and Tuesday from the Downloader's 1d file, Wednesday the current day; the week before is closed.
        var days = new[]
        {
            new Candle(Seconds("2026-12-14T00:00:00Z"), 180, 185, 178, 183.58, 1_830_000),
            new Candle(Seconds("2026-12-15T00:00:00Z"), 183.6, 186, 182, 185, 1_500_000),
            new Candle(Seconds("2026-12-16T00:00:00Z"), 185, 190, 184, 189, 300_000)
        };

        var current = TimeframeAggregator.CurrentCandle(Timeframe.W1, Seconds("2026-12-07T00:00:00Z"), days);

        Assert.Equal(new Candle(Seconds("2026-12-14T00:00:00Z"), 180, 190, 178, 189, 3_630_000), current);
    }

    private static long Seconds(string time)
    {
        return DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeSeconds();
    }
}
