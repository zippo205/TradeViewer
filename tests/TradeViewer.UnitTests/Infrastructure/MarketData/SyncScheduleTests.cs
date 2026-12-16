using TradeViewer.Domain.MarketData;
using TradeViewer.Infrastructure.MarketData.Sync;

namespace TradeViewer.UnitTests.Infrastructure.MarketData;

public class SyncScheduleTests
{
    [Theory]
    [InlineData(Timeframe.M15, "15:22:10", "15:15:30", "15:30:30")]
    [InlineData(Timeframe.M15, "15:15:30", "15:15:30", "15:30:30")]
    [InlineData(Timeframe.M15, "15:15:29", "15:00:30", "15:15:30")]
    [InlineData(Timeframe.M15, "00:00:10", "23:45:30", "00:00:30")] // the last due time was yesterday
    [InlineData(Timeframe.H1, "15:22:10", "15:00:30", "16:00:30")]
    [InlineData(Timeframe.H4, "15:22:10", "12:00:30", "16:00:30")]
    [InlineData(Timeframe.D1, "15:22:10", "00:00:30", "00:00:30")]
    public void New_candles_are_due_30_seconds_after_every_close_of_the_smallest_timeframe(Timeframe smallest, string now, string last, string next)
    {
        var time = At(now);

        var lastDue = SyncSchedule.LastDue(time, smallest);
        var nextDue = SyncSchedule.NextDue(time, smallest);

        Assert.Equal(TimeOnly.Parse(last), TimeOnly.FromDateTime(lastDue.UtcDateTime));
        Assert.Equal(TimeOnly.Parse(next), TimeOnly.FromDateTime(nextDue.UtcDateTime));
        Assert.True(lastDue <= time);
        Assert.True(nextDue > time);
        Assert.Equal(Timeframes.Seconds(smallest), (nextDue - lastDue).TotalSeconds);
    }

    [Theory]
    [InlineData("2026-12-15T07:50:00Z", "2026-12-15T08:15:30Z")] // before the open (08:00 UTC): the first quarter's close
    [InlineData("2026-12-15T12:05:00Z", "2026-12-15T12:15:30Z")] // within the session
    [InlineData("2026-12-15T17:20:00Z", "2026-12-15T17:30:30Z")] // an hour after the close (16:30 UTC): the day's 1d candle
    [InlineData("2026-12-15T17:35:00Z", "2026-12-16T08:15:30Z")] // after that: the next morning
    [InlineData("2026-12-18T18:00:00Z", "2026-12-21T08:15:30Z")] // Friday evening: Monday
    [InlineData("2026-07-01T06:50:00Z", "2026-07-01T07:15:30Z")] // summer: the open is 07:00 UTC
    public void A_Xetra_stock_is_checked_from_its_open_until_an_hour_after_its_close_on_weekdays(string now, string next)
    {
        var periods = CandlePeriods.Exchange("Europe/Berlin", "09:00", "17:30");

        var due = SyncSchedule.NextDue(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture), Timeframe.M15, periods);

        Assert.Equal(DateTimeOffset.Parse(next, System.Globalization.CultureInfo.InvariantCulture), due);
    }

    [Fact]
    public void Crypto_and_a_stock_with_daily_candles_only_keep_the_plain_due_times()
    {
        var now = DateTimeOffset.Parse("2026-12-19T03:05:00Z", System.Globalization.CultureInfo.InvariantCulture); // a Saturday
        var xetra = CandlePeriods.Exchange("Europe/Berlin", "09:00", "17:30");

        Assert.Equal(SyncSchedule.NextDue(now, Timeframe.M15), SyncSchedule.NextDue(now, Timeframe.M15, CandlePeriods.Continuous));
        Assert.Equal(SyncSchedule.NextDue(now, Timeframe.D1), SyncSchedule.NextDue(now, Timeframe.D1, xetra));
    }

    private static DateTimeOffset At(string time)
    {
        return new DateTimeOffset(new DateOnly(2026, 11, 4).ToDateTime(TimeOnly.Parse(time), DateTimeKind.Utc));
    }
}
