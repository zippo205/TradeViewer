using TradeViewer.Application.Abstractions.Messaging;
using TradeViewer.Domain.Assets;
using TradeViewer.Domain.MarketData;
using TradeViewer.Infrastructure.MarketData.Store;

namespace TradeViewer.IntegrationTests.MarketData;

/// <summary>
/// Import of a tradingview asset from real files in the header format, and its candles served along the Xetra
/// session (MD8, MD9, decision 0016).
/// </summary>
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

    [Fact]
    public async Task The_current_hour_of_a_Xetra_stock_starts_at_the_session_open()
    {
        await AddSapWithMorningOf16December();

        var page = await Read("1h");

        Assert.True(page.Partial);
        Assert.False(page.CurrentWithoutVolume);
        Assert.Equal(new Candle(Seconds("2026-12-16T08:00:00Z"), 184, 186, 183.5, 185.5, 400), page.Candles[^1]);
        Assert.Equal(Seconds("2026-12-15T16:00:00Z"), page.Candles[^2].Time); // the 30-minute hour of the day before
    }

    [Fact]
    public async Task The_current_day_of_a_stock_has_no_volume_and_follows_the_closed_days_of_the_1d_file()
    {
        await AddSapWithMorningOf16December();

        var page = await Read("1d");

        Assert.True(page.Partial);
        Assert.True(page.CurrentWithoutVolume);
        Assert.Equal(Seconds("2026-12-16T00:00:00Z"), page.Candles[^1].Time);
        Assert.Equal((184, 186, 183.5, 185.5), (page.Candles[^1].Open, page.Candles[^1].High, page.Candles[^1].Low, page.Candles[^1].Close));
        Assert.Equal(183.58, page.Candles[^2].Close); // the source's day with the closing auction, not the 15m close
    }

    [Fact]
    public async Task The_current_week_of_a_stock_is_built_from_its_official_days_and_the_current_day()
    {
        await AddSapWithMorningOf16December();

        var page = await Read("1w");

        // Monday 2026-12-14 and Tuesday from the 1d file, Wednesday from the 15m candles.
        Assert.True(page.Partial);
        Assert.True(page.CurrentWithoutVolume);
        Assert.Equal(Seconds("2026-12-07T00:00:00Z"), page.Candles[^2].Time);
        Assert.Equal(new Candle(Seconds("2026-12-14T00:00:00Z"), 183.4, 186, 182.06, 185.5, 2113113 + 1833893 + 400), page.Candles[^1]);
    }

    [Fact]
    public async Task A_stock_has_no_4h()
    {
        await AddSapWithMorningOf16December();

        var result = await new CandleSeriesReader(_data.Workspace.Assets, _data.Store)
            .ReadAsync("tradingview", "XETR-SAP", "4h", null, null, 0, CancellationToken.None);

        Assert.Equal(ErrorType.InvalidData, result.Error.Type);
    }

    private async Task AddSapWithMorningOf16December()
    {
        CopyFixture("XETR-SAP");
        var folder = Path.Combine(_data.Workspace.Locations.MarketDataRoot, "tradingview", "XETR-SAP", "15m");
        File.WriteAllLines(Path.Combine(folder, "XETR-SAP-15m-2026-12-16.csv"), new[]
        {
            "timestamp,open,high,low,close,volume",
            "2026-12-16T08:00:00Z,184,185,183.5,184.5,100",
            "2026-12-16T08:15:00Z,184.5,186,184,185.5,300"
        });

        var info = new SymbolInfo("tradingview", "XETR-SAP", "SAP SE", AssetClass.Stock, 0.02,
            new Session(SessionType.Exchange, "Europe/Berlin", "09:00", "17:30"), Timeframes.All, "XETR:SAP", "EUR", "Xetra");
        var history = new AssetHistory(AssetTimeframes.Of(info).ToDictionary(t => t, _ => (DateOnly?)null));
        var asset = await _data.Workspace.Assets.AddAsync(info, history, CancellationToken.None);
        _data.Importer.Rescan(asset!, _ => { }, CancellationToken.None);
    }

    private async Task<TradeViewer.Application.Abstractions.MarketData.CandleSeriesPage> Read(string timeframe)
    {
        var result = await new CandleSeriesReader(_data.Workspace.Assets, _data.Store)
            .ReadAsync("tradingview", "XETR-SAP", timeframe, null, null, 0, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static long Seconds(string time)
    {
        return DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeSeconds();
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
