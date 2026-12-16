using System.Globalization;

namespace TradeViewer.Domain.MarketData;

/// <summary>
/// Which period a candle of a timeframe covers, along the session of an asset (MD3, MD8; decision 0016).
/// <para>
/// Continuous (crypto): intraday candles count from 00:00 UTC, a day runs 00:00 to 00:00 UTC, a week starts on
/// Monday. Exchange hours (stocks, ETFs): intraday candles count from the session open in the exchange's time
/// zone, the last one of a day ends at the close (US 1h 15:30-16:00); daily and weekly candles are labelled
/// 00:00 UTC of their trading date (weekly: its Monday), as the Downloader writes them.
/// </para>
/// </summary>
public abstract class CandlePeriods
{
    private const long Day = 24 * 60 * 60;

    /// <summary>Around the clock, cut in UTC.</summary>
    public static CandlePeriods Continuous { get; } = new ContinuousPeriods();

    /// <summary>An exchange session: open and close are local times in the time zone (an IANA id such as Europe/Berlin).</summary>
    public static CandlePeriods Exchange(string timeZone, string open, string close)
    {
        return new ExchangePeriods(
            TimeZoneInfo.FindSystemTimeZoneById(timeZone),
            TimeOnly.ParseExact(open, "HH:mm", CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(close, "HH:mm", CultureInfo.InvariantCulture));
    }

    /// <summary>True for an exchange session: no 4h (decisions 0008, 0015), daily candles from their files (MD9).</summary>
    public abstract bool HasExchangeHours { get; }

    /// <summary>The trading date a time belongs to: the UTC date, or the exchange's local date.</summary>
    public abstract DateOnly TradingDate(long time);

    /// <summary>The open time of the candle of the timeframe that contains the time.</summary>
    public abstract long OpenTime(Timeframe timeframe, long time);

    /// <summary>
    /// When the candle that opened at the open time ends: for an exchange the last intraday candle of a day ends at
    /// the close; a daily or weekly candle ends at the next label (its open time is a label, not an instant).
    /// </summary>
    public abstract long CloseTime(Timeframe timeframe, long openTime);

    /// <summary>The instant a trading day is over for the session: 00:00 UTC of the next day, or the exchange's close.</summary>
    public abstract long SessionClose(DateOnly tradingDate);

    /// <summary>The instant a trading day starts: 00:00 UTC, or the exchange's open.</summary>
    public abstract long SessionOpen(DateOnly tradingDate);

    /// <summary>00:00 UTC of a date as Unix seconds: the label of its daily candle.</summary>
    public static long Label(DateOnly date)
    {
        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private static DateOnly UtcDate(long time)
    {
        return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime);
    }

    private static DateOnly MondayOf(DateOnly date)
    {
        var sinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-sinceMonday);
    }

    private sealed class ContinuousPeriods : CandlePeriods
    {
        public override bool HasExchangeHours => false;

        public override DateOnly TradingDate(long time)
        {
            return UtcDate(time);
        }

        public override long OpenTime(Timeframe timeframe, long time)
        {
            return Timeframes.OpenTime(timeframe, time);
        }

        public override long CloseTime(Timeframe timeframe, long openTime)
        {
            return Timeframes.CloseTime(timeframe, openTime);
        }

        public override long SessionClose(DateOnly tradingDate)
        {
            return Label(tradingDate) + Day;
        }

        public override long SessionOpen(DateOnly tradingDate)
        {
            return Label(tradingDate);
        }
    }

    private sealed class ExchangePeriods : CandlePeriods
    {
        private readonly TimeZoneInfo _zone;
        private readonly TimeOnly _open;
        private readonly TimeOnly _close;

        public ExchangePeriods(TimeZoneInfo zone, TimeOnly open, TimeOnly close)
        {
            _zone = zone;
            _open = open;
            _close = close;
        }

        public override bool HasExchangeHours => true;

        public override DateOnly TradingDate(long time)
        {
            var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(time), _zone);
            return DateOnly.FromDateTime(local.DateTime);
        }

        public override long OpenTime(Timeframe timeframe, long time)
        {
            var date = TradingDate(time);
            switch (timeframe)
            {
                case Timeframe.D1:
                    return Label(date);
                case Timeframe.W1:
                    return Label(MondayOf(date));
                default:
                    // Counted from the open of the day, in the offset of that day (summer time).
                    var open = SessionOpen(date);
                    var seconds = Timeframes.Seconds(timeframe);
                    var steps = (time - open) / seconds - ((time - open) % seconds < 0 ? 1 : 0);
                    return open + steps * seconds;
            }
        }

        public override long CloseTime(Timeframe timeframe, long openTime)
        {
            switch (timeframe)
            {
                case Timeframe.D1:
                case Timeframe.W1:
                    return Timeframes.CloseTime(timeframe, openTime);
                default:
                    return Math.Min(openTime + Timeframes.Seconds(timeframe), SessionClose(TradingDate(openTime)));
            }
        }

        public override long SessionClose(DateOnly tradingDate)
        {
            return Instant(tradingDate, _close);
        }

        public override long SessionOpen(DateOnly tradingDate)
        {
            return Instant(tradingDate, _open);
        }

        private long Instant(DateOnly date, TimeOnly localTime)
        {
            var local = date.ToDateTime(localTime, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, _zone.GetUtcOffset(local)).ToUnixTimeSeconds();
        }
    }
}
