namespace TradeViewer.Domain.MarketData;

/// <summary>
/// Builds candles of a timeframe from candles of a smaller one. Today only the current candle (MD8); building whole
/// timeframes a source lacks follows with Forex (MD3).
/// </summary>
public static class TimeframeAggregator
{
    /// <summary>The current candle for a continuous session in UTC; see the overload with the periods.</summary>
    public static Candle? CurrentCandle(Timeframe timeframe, long? lastClosedTime, IReadOnlyList<Candle> smallest)
    {
        return CurrentCandle(timeframe, lastClosedTime, smallest, CandlePeriods.Continuous);
    }

    /// <summary>
    /// The candle in progress of a timeframe: open of the first small candle of its period, high and low over
    /// all, close of the last, volume summed. It can be incomplete when small candles are missing.
    /// <para>
    /// The small candles are either intraday candles (real open times, cut along the session) or daily candles
    /// for a weekly one: their open times are labels at 00:00 UTC of the trading date, so they are grouped with
    /// <see cref="CandlePeriods.Continuous"/> (decision 0016, the week of a stock from its official days).
    /// </para>
    /// </summary>
    /// <param name="timeframe">The timeframe of the chart.</param>
    /// <param name="lastClosedTime">The open time of the newest closed candle the Downloader delivered for it, or null.</param>
    /// <param name="smallest">Closed candles of a smaller timeframe, oldest first, reaching to the newest one.</param>
    /// <param name="periods">The periods of the asset's session.</param>
    /// <returns>
    /// The current candle, or null when there is none: no small candles, or the Downloader has already
    /// delivered the candle of the period the newest small candle belongs to.
    /// </returns>
    public static Candle? CurrentCandle(Timeframe timeframe, long? lastClosedTime, IReadOnlyList<Candle> smallest, CandlePeriods periods)
    {
        if (smallest.Count == 0)
        {
            return null;
        }

        // Only the period of the newest small candle: an older period the Downloader has not delivered is not invented (MD1).
        var period = periods.OpenTime(timeframe, smallest[smallest.Count - 1].Time);
        if (lastClosedTime != null && period <= lastClosedTime.Value)
        {
            return null;
        }

        Candle? current = null;
        foreach (var candle in smallest)
        {
            if (periods.OpenTime(timeframe, candle.Time) != period)
            {
                continue;
            }

            current = current == null
                ? candle with { Time = period }
                : current.Value with
                {
                    High = Math.Max(current.Value.High, candle.High),
                    Low = Math.Min(current.Value.Low, candle.Low),
                    Close = candle.Close,
                    Volume = current.Value.Volume + candle.Volume
                };
        }

        return current;
    }
}
