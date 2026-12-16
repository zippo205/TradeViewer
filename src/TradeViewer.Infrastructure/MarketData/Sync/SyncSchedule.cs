using TradeViewer.Domain.MarketData;

namespace TradeViewer.Infrastructure.MarketData.Sync;

/// <summary>
/// When the Downloader is expected to have written new candles of an asset: after every close of the asset's
/// smallest timeframe, 30 seconds later (its update cycle starts at :00:30, :15:30, ... UTC) (MD2). For an asset with
/// exchange hours only within its session windows: from the open until an hour after the close, Monday to Friday
/// in the exchange's time zone (decision 0016). The data comes about 15 minutes late, and the trading day counts as
/// over 30 minutes after the close, when the Downloader writes the day's 1d candle. Holidays are not known: on a
/// holiday the sync checks and finds nothing.
/// </summary>
public static class SyncSchedule
{
    public static readonly TimeSpan CycleOffset = TimeSpan.FromSeconds(30);

    /// <summary>How long after the close of a session the sync still checks.</summary>
    public static readonly TimeSpan AfterClose = TimeSpan.FromHours(1);

    /// <summary>The latest due time that is not after now.</summary>
    public static DateTimeOffset LastDue(DateTimeOffset now, Timeframe smallest)
    {
        var shifted = now.ToUnixTimeSeconds() - (long)CycleOffset.TotalSeconds;
        var close = Timeframes.OpenTime(smallest, shifted);
        return DateTimeOffset.FromUnixTimeSeconds(close) + CycleOffset;
    }

    /// <summary>The first due time after now.</summary>
    public static DateTimeOffset NextDue(DateTimeOffset now, Timeframe smallest)
    {
        return LastDue(now, smallest).AddSeconds(Timeframes.Seconds(smallest));
    }

    /// <summary>The first due time after now within a session window of the asset.</summary>
    public static DateTimeOffset NextDue(DateTimeOffset now, Timeframe smallest, CandlePeriods periods)
    {
        var due = NextDue(now, smallest);
        if (!periods.HasExchangeHours || Timeframes.Seconds(smallest) >= Timeframes.Seconds(Timeframe.D1))
        {
            return due;
        }

        // At most a long weekend ahead; without a window found (a session the periods cannot place) the plain due time.
        var step = TimeSpan.FromSeconds(Timeframes.Seconds(smallest));
        for (var candidate = due; candidate < due.AddDays(5); candidate += step)
        {
            if (InWindow(candidate - CycleOffset, periods))
            {
                return candidate;
            }
        }

        return due;
    }

    private static bool InWindow(DateTimeOffset time, CandlePeriods periods)
    {
        var seconds = time.ToUnixTimeSeconds();
        var date = periods.TradingDate(seconds);
        if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
        {
            return false;
        }

        return seconds > periods.SessionOpen(date) && seconds <= periods.SessionClose(date) + (long)AfterClose.TotalSeconds;
    }
}
