using TradeViewer.Domain.Assets;
using TradeViewer.Domain.MarketData;

namespace TradeViewer.IntegrationTests.MarketData;

/// <summary>Import of a tradingview asset from real files in the header format (decision 0016).</summary>
public sealed class TradingViewImportTests : IDisposable
{
    private readonly MarketDataFixture _data = new MarketDataFixture();

    public void Dispose()
    {
        _data.Dispose();
    }

    [Fact]
    public void The_files_of_a_Xetra_stock_are_imported_in_its_timeframes_without_4h()
    {
        CopyFixture("XETR-SAP");
        var info = new SymbolInfo("tradingview", "XETR-SAP", "SAP SE", AssetClass.Stock, 0.02,
            new Session(SessionType.Exchange, "Europe/Berlin", "09:00", "17:30"), Timeframes.All, "XETR:SAP");
        var asset = new Asset(info, new AssetHistory(AssetTimeframes.Of(info).ToDictionary(t => t, _ => (DateOnly?)null)), 1, true);

        var changed = _data.Importer.Rescan(asset, _ => { }, CancellationToken.None);

        Assert.Equal(new[] { Timeframe.W1, Timeframe.D1, Timeframe.H1, Timeframe.M15 }, changed);
        Assert.Equal(2 * 34, _data.Candles("XETR-SAP", Timeframe.M15, "tradingview").Count);
        Assert.Contains(_data.Candles("XETR-SAP", Timeframe.D1, "tradingview"), day => day.Close == 183.58);
        Assert.Empty(_data.Store.GetImportErrors("tradingview", "XETR-SAP"));
    }

    private void CopyFixture(string symbol)
    {
        var from = Path.Combine(Fixtures.MarketDataRoot, "tradingview", symbol);
        var to = Path.Combine(_data.Workspace.Locations.MarketDataRoot, "tradingview", symbol);
        foreach (var file in Directory.EnumerateFiles(from, "*.csv", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
