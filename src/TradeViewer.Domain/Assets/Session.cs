using TradeViewer.Domain.MarketData;

namespace TradeViewer.Domain.Assets;

public enum SessionType
{
    /// <summary>Trades around the clock (crypto): days and weeks are cut in UTC.</summary>
    Continuous,

    /// <summary>An exchange with an open and a close in its time zone (stocks, ETFs).</summary>
    Exchange,

    /// <summary>The trading day runs from 17:00 to 17:00 New York time (Forex).</summary>
    NewYorkClose
}

/// <summary>How the candles of an asset are aligned. Open and close are local times (HH:mm) of an exchange session.</summary>
public sealed record Session(SessionType Type, string TimeZone, string? Open, string? Close)
{
    public static Session ContinuousUtc { get; } = new Session(SessionType.Continuous, "UTC", null, null);

    /// <summary>
    /// Trades in exchange hours (stocks, ETFs): no 4h (decisions 0008, 0015), daily and weekly candles only from
    /// their files (MD9). What counts is the session, not the asset class.
    /// </summary>
    public bool HasExchangeHours => Type == SessionType.Exchange;

    /// <summary>
    /// The periods of the asset's candles along this session. An exchange session without open and close (not
    /// delivered by the source) is cut like a continuous one; Forex (New York close) is not charted yet.
    /// </summary>
    public CandlePeriods Periods => HasExchangeHours && Open != null && Close != null
        ? CandlePeriods.Exchange(TimeZone, Open, Close)
        : CandlePeriods.Continuous;
}
