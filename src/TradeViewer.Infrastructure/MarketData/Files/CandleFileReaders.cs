using TradeViewer.Application.Abstractions.MarketData;

namespace TradeViewer.Infrastructure.MarketData.Files;

/// <summary>
/// The reader of each source's file format (docs/knowledge/downloader-interface.md): binance writes the Binance
/// kline format, tradingview and yahoo the header format.
/// </summary>
public sealed class CandleFileReaders
{
    private readonly IReadOnlyDictionary<string, ICandleFileReader> _bySource;

    public CandleFileReaders(BinanceCandleFileReader binance, HeaderCandleFileReader header)
    {
        _bySource = new Dictionary<string, ICandleFileReader>(StringComparer.Ordinal)
        {
            ["binance"] = binance,
            ["tradingview"] = header,
            ["yahoo"] = header
        };
    }

    /// <summary>The reader for the files of a source, or null for a source whose format is not known.</summary>
    public ICandleFileReader? For(string source)
    {
        return _bySource.TryGetValue(source, out var reader) ? reader : null;
    }
}
