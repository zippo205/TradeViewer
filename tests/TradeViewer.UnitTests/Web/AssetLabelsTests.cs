using TradeViewer.Web.Charting;

namespace TradeViewer.UnitTests.Web;

/// <summary>CH1: the chart's title line names source, exchange and currency when they are known.</summary>
public class AssetLabelsTests
{
    [Fact]
    public void The_origin_names_what_is_known()
    {
        Assert.Equal("tradingview · Xetra · EUR", AssetLabels.Origin("tradingview", "Xetra", "EUR"));
        Assert.Equal("tradingview · USD", AssetLabels.Origin("tradingview", null, "USD"));
        Assert.Equal("binance", AssetLabels.Origin("binance", null, null));
    }
}
