using TradeViewer.Application.Abstractions.Messaging;
using TradeViewer.Domain.MarketData;
using TradeViewer.Infrastructure.MarketData.Files;

namespace TradeViewer.IntegrationTests.MarketData;

/// <summary>
/// MD1, MD6 and MD9 for the header format of tradingview: real files are read unchanged; a file that breaks a rule
/// is refused with file name and line.
/// </summary>
public class HeaderCandleFileReaderTests : IDisposable
{
    private const string Header = "timestamp,open,high,low,close,volume";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tradeviewer-tests", Guid.NewGuid().ToString("N"));
    private readonly HeaderCandleFileReader _reader = new HeaderCandleFileReader();

    public HeaderCandleFileReaderTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void A_Xetra_day_has_34_quarter_hours_from_09_00_to_17_15_Berlin_time()
    {
        var candles = ReadFixture("XETR-SAP", "15m", "XETR-SAP-15m-2026-12-15.csv");

        Assert.Equal(34, candles.Count);
        Assert.Equal(Seconds("2026-12-15T08:00:00Z"), candles[0].Time);
        Assert.Equal(new Candle(Seconds("2026-12-15T16:15:00Z"), 183, 183.58, 182.9, 183.42, 117340), candles[33]);
    }

    [Fact]
    public void The_daily_candle_of_Xetra_is_the_sources_own_with_the_closing_auction()
    {
        var days = ReadFixture("XETR-SAP", "1d", "XETR-SAP-1d-2026-12.csv");
        var quarters = ReadFixture("XETR-SAP", "15m", "XETR-SAP-15m-2026-12-15.csv");

        var day = days.Single(candle => candle.Time == Seconds("2026-12-15T00:00:00Z"));
        Assert.Equal(183.58, day.Close);
        Assert.Equal(1833893, day.Volume);
        Assert.NotEqual(quarters.Sum(candle => candle.Volume), day.Volume);
    }

    [Fact]
    public void New_York_hours_move_with_the_summer_time_and_the_last_one_starts_at_15_30()
    {
        var friday = ReadFixture("NASDAQ-AAPL", "1h", "NASDAQ-AAPL-1h-2026-03-06.csv");
        var monday = ReadFixture("NASDAQ-AAPL", "1h", "NASDAQ-AAPL-1h-2026-03-09.csv");

        Assert.Equal(7, friday.Count);
        Assert.Equal(Seconds("2026-03-06T14:30:00Z"), friday[0].Time);
        Assert.Equal(Seconds("2026-03-06T20:30:00Z"), friday[6].Time);
        Assert.Equal(Seconds("2026-03-09T13:30:00Z"), monday[0].Time);
    }

    [Fact]
    public void Weekly_candles_are_labelled_with_the_Monday_in_a_yearly_file()
    {
        var weeks = ReadFixture("XETR-SAP", "1w", "XETR-SAP-1w-2026.csv");

        Assert.All(weeks, week => Assert.Equal(DayOfWeek.Monday, DateTimeOffset.FromUnixTimeSeconds(week.Time).DayOfWeek));
        Assert.All(weeks, week => Assert.Equal(0, week.Time % 86400));
    }

    [Fact]
    public void Columns_are_found_by_name_and_optional_ones_are_not_read()
    {
        var result = Read("X-15m-2026-12-15.csv",
            "volume,timestamp,open_interest,high,low,open,close",
            "12,2026-12-15T08:00:00Z,,101,99,100,100.5");

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.Equal(new Candle(Seconds("2026-12-15T08:00:00Z"), 100, 101, 99, 100.5, 12), result.Value.Single());
    }

    [Theory]
    [InlineData("2026-12-15T08:00:00Z,100,101,99,,12", "line 2: the column close is empty")]
    [InlineData("2026-12-15 08:00:00,100,101,99,100.5,12", "line 2: the timestamp is not an ISO 8601 UTC time")]
    [InlineData("2026-12-15T08:00:00Z,100,101,99,abc,12", "line 2: the column close is not a number")]
    [InlineData("2026-12-15T08:00:00Z,100,101,99", "line 2: the row has fewer columns than the header")]
    [InlineData("2026-12-16T08:00:00Z,100,101,99,100.5,12", "line 2: open time lies outside the period of the file")]
    [InlineData("2026-12-15T08:00:00Z,100,98,99,100.5,12", "line 2: high is below open or close")]
    public void A_row_that_breaks_a_rule_refuses_the_file_with_its_line(string row, string message)
    {
        var result = Read("X-15m-2026-12-15.csv", Header, row);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.InvalidData, result.Error.Type);
        Assert.StartsWith("X-15m-2026-12-15.csv, " + message, result.Error.Message);
    }

    [Fact]
    public void A_file_without_a_required_column_or_without_a_header_is_refused()
    {
        var noVolume = Read("X-15m-2026-12-15.csv", "timestamp,open,high,low,close", "2026-12-15T08:00:00Z,100,101,99,100.5");
        var empty = Read("X-15m-2026-12-15.csv");

        Assert.Equal("X-15m-2026-12-15.csv, line 1: the header row has no column volume", noVolume.Error.Message);
        Assert.Equal("X-15m-2026-12-15.csv, line 1: the header row is missing", empty.Error.Message);
    }

    [Fact]
    public void A_header_without_rows_is_an_empty_file_and_rows_must_increase()
    {
        Assert.Empty(Read("X-15m-2026-12-15.csv", Header).Value);

        var twice = Read("X-15m-2026-12-15.csv", Header,
            "2026-12-15T08:15:00Z,100,101,99,100.5,12",
            "2026-12-15T08:00:00Z,100,101,99,100.5,12");
        Assert.Equal("X-15m-2026-12-15.csv, line 3: open time is not after the row before", twice.Error.Message);
    }

    [Fact]
    public void The_reader_is_chosen_by_the_source()
    {
        var readers = new CandleFileReaders(new BinanceCandleFileReader(), new HeaderCandleFileReader());

        Assert.IsType<BinanceCandleFileReader>(readers.For("binance"));
        Assert.IsType<HeaderCandleFileReader>(readers.For("tradingview"));
        Assert.Null(readers.For("unknown"));
    }

    private IReadOnlyList<Candle> ReadFixture(string symbol, string timeframe, string name)
    {
        CandleFileRules.TryParseName(name, out var file);
        var result = _reader.Read(Fixtures.CandleFile("tradingview", symbol, timeframe, name), file!);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.Equal(symbol, file!.Symbol);
        return result.Value;
    }

    private Result<IReadOnlyList<Candle>> Read(string name, params string[] lines)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, string.Join("\n", lines));
        CandleFileRules.TryParseName(name, out var file);
        return _reader.Read(path, file!);
    }

    private static long Seconds(string time)
    {
        return DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeSeconds();
    }
}
