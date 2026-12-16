namespace TradeViewer.Web.Charting;

/// <summary>How the origin of an asset is named next to it: its source and, when known, its exchange and currency (CH1).</summary>
public static class AssetLabels
{
    /// <summary>For example "tradingview · Xetra · EUR", or "binance".</summary>
    public static string Origin(string source, string? exchange, string? currency)
    {
        var parts = new List<string> { source };
        if (!string.IsNullOrEmpty(exchange))
        {
            parts.Add(exchange);
        }

        if (!string.IsNullOrEmpty(currency))
        {
            parts.Add(currency);
        }

        return string.Join(" · ", parts);
    }
}
