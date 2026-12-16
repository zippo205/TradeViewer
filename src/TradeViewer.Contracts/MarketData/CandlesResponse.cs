namespace TradeViewer.Contracts.MarketData;

/// <summary>
/// Candles as column arrays, oldest first: open times in Unix seconds (UTC), open, high, low, close, volume.
/// Partial: the last element is the current candle, still in progress and built by TradeViewer (MD8). Its volume is
/// null when it is not shown: the current 1d and 1w candle of an asset with exchange hours (decision 0016).
/// </summary>
public sealed record CandlesResponse(long[] T, double[] O, double[] H, double[] L, double[] C, double?[] V, bool Partial);
