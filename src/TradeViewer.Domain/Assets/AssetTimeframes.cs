using TradeViewer.Domain.MarketData;

namespace TradeViewer.Domain.Assets;

/// <summary>
/// The timeframes an asset has (AS3, MD3): those its source provides, without 4h for an asset with exchange hours,
/// also when the source delivers it (decisions 0008, 0015). They are subscribed, imported and charted.
/// </summary>
public static class AssetTimeframes
{
    public static IReadOnlyList<Timeframe> Of(SymbolInfo info)
    {
        return info.SourceTimeframes
            .Where(timeframe => !(info.Session.HasExchangeHours && timeframe == Timeframe.H4))
            .ToList();
    }
}
