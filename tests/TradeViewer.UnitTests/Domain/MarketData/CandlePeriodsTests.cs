using System.Globalization;
using TradeViewer.Domain.Assets;
using TradeViewer.Domain.MarketData;

namespace TradeViewer.UnitTests.Domain.MarketData;

/// <summary>
/// Decision 0016: the periods of candles along an exchange session, in UTC, across the changes to and from summer
/// time (2026: US on March 8 and November 1, Europe on March 29 and October 25).
/// </summary>
public class CandlePeriodsTests
{
    private static readonly CandlePeriods NewYork = CandlePeriods.Exchange("America/New_York", "09:30", "16:00");
    private static readonly CandlePeriods Xetra = CandlePeriods.Exchange("Europe/Berlin", "09:00", "17:30");

    [Theory]
    [InlineData("2026-01-15T15:47:00Z", "2026-01-15T15:30:00Z")] // winter: open 14:30 UTC
    [InlineData("2026-01-15T14:30:00Z", "2026-01-15T14:30:00Z")]
    [InlineData("2026-03-06T14:45:00Z", "2026-03-06T14:30:00Z")] // Friday before the change
    [InlineData("2026-03-09T13:45:00Z", "2026-03-09T13:30:00Z")] // Monday after it: open 13:30 UTC
    [InlineData("2026-07-01T19:59:00Z", "2026-07-01T19:30:00Z")] // the last hour of a summer day
    public void An_hour_of_New_York_counts_from_the_open_in_the_offset_of_its_day(string time, string open)
    {
        Assert.Equal(Seconds(open), NewYork.OpenTime(Timeframe.H1, Seconds(time)));
    }

    [Fact]
    public void The_last_hour_of_a_New_York_day_ends_at_the_close_after_30_minutes()
    {
        var lastHour = Seconds("2026-01-15T20:30:00Z");

        Assert.Equal(Seconds("2026-01-15T21:00:00Z"), NewYork.CloseTime(Timeframe.H1, lastHour));
        Assert.Equal(Seconds("2026-01-15T20:30:00Z"), NewYork.CloseTime(Timeframe.H1, Seconds("2026-01-15T19:30:00Z")));
    }

    [Theory]
    [InlineData("2026-12-15T16:20:00Z", Timeframe.M15, "2026-12-15T16:15:00Z")] // winter: 17:15 local
    [InlineData("2026-12-15T16:20:00Z", Timeframe.H1, "2026-12-15T16:00:00Z")] // the 17:00 hour, 30 minutes long
    [InlineData("2026-03-16T08:10:00Z", Timeframe.H1, "2026-03-16T08:00:00Z")] // US already in summer time, Europe not
    [InlineData("2026-04-01T15:10:00Z", Timeframe.H1, "2026-04-01T15:00:00Z")] // summer: 17:00 local is 15:00 UTC
    public void A_candle_of_Xetra_counts_from_09_00_Berlin_time(string time, Timeframe timeframe, string open)
    {
        Assert.Equal(Seconds(open), Xetra.OpenTime(timeframe, Seconds(time)));
    }

    [Fact]
    public void The_17_00_hour_of_Xetra_ends_at_17_30()
    {
        Assert.Equal(Seconds("2026-04-01T15:30:00Z"), Xetra.CloseTime(Timeframe.H1, Seconds("2026-04-01T15:00:00Z")));
        Assert.Equal(Seconds("2026-12-15T16:30:00Z"), Xetra.SessionClose(new DateOnly(2026, 12, 15)));
    }

    [Fact]
    public void Daily_and_weekly_candles_are_labelled_00_00_UTC_of_the_trading_date()
    {
        var lateInNewYork = Seconds("2026-01-16T01:00:00Z"); // 20:00 on January 15 in New York

        Assert.Equal(new DateOnly(2026, 1, 15), NewYork.TradingDate(lateInNewYork));
        Assert.Equal(Seconds("2026-01-15T00:00:00Z"), NewYork.OpenTime(Timeframe.D1, Seconds("2026-01-15T20:45:00Z")));
        Assert.Equal(Seconds("2026-01-12T00:00:00Z"), NewYork.OpenTime(Timeframe.W1, Seconds("2026-01-16T15:00:00Z")));
        Assert.Equal(Seconds("2026-01-16T00:00:00Z"), NewYork.CloseTime(Timeframe.D1, Seconds("2026-01-15T00:00:00Z")));
        Assert.Equal(new DateOnly(2026, 12, 16), Xetra.TradingDate(Seconds("2026-12-15T23:30:00Z")));
    }

    [Fact]
    public void The_continuous_periods_are_those_of_UTC()
    {
        var time = Seconds("2026-01-15T15:47:00Z");

        Assert.False(CandlePeriods.Continuous.HasExchangeHours);
        Assert.Equal(Timeframes.OpenTime(Timeframe.H1, time), CandlePeriods.Continuous.OpenTime(Timeframe.H1, time));
        Assert.Equal(Seconds("2026-01-16T00:00:00Z"), CandlePeriods.Continuous.SessionClose(new DateOnly(2026, 1, 15)));
    }

    [Fact]
    public void A_session_gives_the_periods_of_its_type()
    {
        var exchange = new Session(SessionType.Exchange, "Europe/Berlin", "09:00", "17:30");
        var withoutHours = new Session(SessionType.Exchange, "Europe/Berlin", null, null);

        Assert.True(exchange.HasExchangeHours);
        Assert.True(exchange.Periods.HasExchangeHours);
        Assert.True(withoutHours.HasExchangeHours);
        Assert.False(withoutHours.Periods.HasExchangeHours);
        Assert.False(Session.ContinuousUtc.HasExchangeHours);
    }

    [Fact]
    public void An_asset_with_exchange_hours_has_no_4h_although_its_source_delivers_it()
    {
        var all = new[] { Timeframe.M15, Timeframe.H1, Timeframe.H4, Timeframe.D1, Timeframe.W1 };
        var stock = new SymbolInfo("tradingview", "XETR-SAP", "SAP SE", AssetClass.Stock, 0.02,
            new Session(SessionType.Exchange, "Europe/Berlin", "09:00", "17:30"), all, "XETR:SAP");
        var crypto = stock with { Source = "binance", Symbol = "BTCUSDT", Session = Session.ContinuousUtc, SourceSymbol = null };

        Assert.Equal(new[] { Timeframe.M15, Timeframe.H1, Timeframe.D1, Timeframe.W1 }, AssetTimeframes.Of(stock));
        Assert.Equal(all, AssetTimeframes.Of(crypto));
    }

    private static long Seconds(string time)
    {
        return DateTimeOffset.Parse(time, CultureInfo.InvariantCulture).ToUnixTimeSeconds();
    }
}
