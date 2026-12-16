namespace TradeViewer.Domain.Assets;

/// <summary>
/// The sources whose symbols can be added (AS2): those TradeViewer can chart. binance writes the Binance spot format
/// with a continuous session (crypto); tradingview the header format with exchange sessions (US and Xetra stocks and
/// ETFs, decision 0016). yahoo, which the Downloader's catalog also lists, stays a test source of the Downloader.
/// </summary>
public static class SymbolSources
{
    public static IReadOnlyList<string> Chartable { get; } = new[] { "binance", "tradingview" };

    public static bool IsChartable(string? source)
    {
        return source != null && Chartable.Contains(source);
    }
}
