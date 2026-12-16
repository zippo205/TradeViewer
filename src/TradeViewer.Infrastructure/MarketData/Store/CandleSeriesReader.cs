using TradeViewer.Application.Abstractions.MarketData;
using TradeViewer.Application.Abstractions.Messaging;
using TradeViewer.Application.Abstractions.Workspace;
using TradeViewer.Domain.Assets;
using TradeViewer.Domain.MarketData;

namespace TradeViewer.Infrastructure.MarketData.Store;

/// <summary>Reads pages of candles from the candle store and adds the current candle (see <see cref="ICandleSeriesReader"/>).</summary>
public sealed class CandleSeriesReader : ICandleSeriesReader
{
    private readonly IAssetRepository _assets;
    private readonly ICandleStore _store;

    public CandleSeriesReader(IAssetRepository assets, ICandleStore store)
    {
        _assets = assets;
        _store = store;
    }

    public async Task<Result<CandleSeriesPage>> ReadAsync(
        string source, string symbol, string timeframe, long? to, int? limit, int warmUp, CancellationToken cancellationToken)
    {
        if (limit != null && (limit < 1 || limit > ICandleSeriesReader.MaxLimit))
        {
            return Error.Validation(
                "candles.limit",
                "The limit must be between 1 and " + ICandleSeriesReader.MaxLimit + ".",
                new Dictionary<string, string[]> { ["limit"] = new[] { "Must be between 1 and " + ICandleSeriesReader.MaxLimit + "." } });
        }

        var asset = await _assets.GetAsync(source, symbol, cancellationToken);
        if (asset == null)
        {
            return Error.NotFound("asset.notFound", "There is no asset " + source + "/" + symbol + ".");
        }

        if (!Timeframes.TryParse(timeframe, out var frame) || !asset.History.Has(frame))
        {
            return Error.InvalidData("candles.timeframe", source + "/" + symbol + " has no timeframe " + timeframe + ".");
        }

        var series = new SeriesKey(asset.Source, asset.Symbol, frame);
        var candles = _store.GetCandles(series, to, limit ?? ICandleSeriesReader.DefaultLimit);

        // The current candle belongs to the latest page of a timeframe above the smallest one (MD8).
        Candle? current = null;
        var smallest = asset.History.Timeframes[0];
        var periods = asset.Info.Session.Periods;
        if (to == null && frame != smallest)
        {
            long? lastClosed = candles.Count > 0 ? candles[candles.Count - 1].Time : null;
            current = periods.HasExchangeHours && frame == Timeframe.W1 && asset.History.Has(Timeframe.D1)
                ? CurrentWeekFromDays(asset, lastClosed, smallest, periods)
                : CurrentFromSmallest(asset, frame, lastClosed, smallest, periods);
        }

        // The candles before the page, for a calculation that looks back (IN1).
        IReadOnlyList<Candle> before = warmUp > 0 && candles.Count > 0
            ? _store.GetCandles(series, candles[0].Time, warmUp)
            : Array.Empty<Candle>();

        var all = new List<Candle>(before.Count + candles.Count + 1);
        all.AddRange(before);
        all.AddRange(candles);
        if (current != null)
        {
            all.Add(current.Value);
        }

        // The volume of a stock's current day or week would be that of the intraday candles, not the day's (decision 0016).
        var withoutVolume = current != null && periods.HasExchangeHours && (frame == Timeframe.D1 || frame == Timeframe.W1);
        return Result.Success(new CandleSeriesPage(all, before.Count, current != null, withoutVolume));
    }

    /// <summary>The current candle built from the smallest timeframe since the last closed candle, along the session.</summary>
    private Candle? CurrentFromSmallest(Asset asset, Timeframe frame, long? lastClosed, Timeframe smallest, CandlePeriods periods)
    {
        var series = new SeriesKey(asset.Source, asset.Symbol, smallest);
        var small = lastClosed == null
            ? _store.GetCandles(series, null, MaxSmallCandles(frame, smallest))
            : _store.GetCandlesFrom(series, periods.CloseTime(frame, lastClosed.Value));

        return TimeframeAggregator.CurrentCandle(frame, lastClosed, small, periods);
    }

    /// <summary>
    /// The current week of an asset with exchange hours (P1 of the plan, decision 0016): the closed daily candles of the
    /// week from the Downloader's 1d file, which carry the closing auction and the volume of all venues, and the
    /// current day built from the smallest timeframe.
    /// </summary>
    private Candle? CurrentWeekFromDays(Asset asset, long? lastClosedWeek, Timeframe smallest, CandlePeriods periods)
    {
        var dailySeries = new SeriesKey(asset.Source, asset.Symbol, Timeframe.D1);
        var days = new List<Candle>(lastClosedWeek == null
            ? _store.GetCandles(dailySeries, null, 7)
            : _store.GetCandlesFrom(dailySeries, Timeframes.CloseTime(Timeframe.W1, lastClosedWeek.Value)));

        var newestDay = days.Count > 0 ? days : _store.GetCandles(dailySeries, null, 1);
        long? lastClosedDay = newestDay.Count > 0 ? newestDay[newestDay.Count - 1].Time : null;
        var today = smallest == Timeframe.D1 ? null : CurrentFromSmallest(asset, Timeframe.D1, lastClosedDay, smallest, periods);
        if (today != null)
        {
            days.Add(today.Value);
        }

        // Daily candles are labelled 00:00 UTC of their trading date, so their week is cut in UTC.
        return TimeframeAggregator.CurrentCandle(Timeframe.W1, lastClosedWeek, days);
    }

    /// <summary>As many small candles as one candle of the timeframe can hold.</summary>
    private static int MaxSmallCandles(Timeframe timeframe, Timeframe smallest)
    {
        return (int)(Timeframes.Seconds(timeframe) / Timeframes.Seconds(smallest));
    }
}
