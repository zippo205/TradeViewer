using System.Globalization;
using TradeViewer.Application.Abstractions.MarketData;
using TradeViewer.Application.Abstractions.Messaging;
using TradeViewer.Domain.MarketData;

namespace TradeViewer.Infrastructure.MarketData.Files;

/// <summary>
/// The header format of the Downloader (docs/knowledge/downloader-interface.md, sources tradingview and yahoo):
/// comma separated with a header row; the columns timestamp, open, high, low, close and volume are found by
/// name, further columns (open_interest, funding_rate, ...) are not read. The timestamp is ISO 8601 UTC with Z,
/// e.g. 2026-10-01T13:30:00Z. An empty value is allowed in optional columns only.
/// </summary>
public sealed class HeaderCandleFileReader : ICandleFileReader
{
    private static readonly string[] Required = { "timestamp", "open", "high", "low", "close", "volume" };

    public Result<IReadOnlyList<Candle>> Read(string path, CandleFile file)
    {
        var candles = new List<Candle>();
        long? previousTime = null;
        int[]? columns = null;
        var lineNumber = 0;
        var blankLine = 0;

        try
        {
            foreach (var line in File.ReadLines(path))
            {
                lineNumber++;

                if (line.Length == 0)
                {
                    // Empty lines are fine at the end of the file only.
                    blankLine = blankLine == 0 ? lineNumber : blankLine;
                    continue;
                }

                if (blankLine != 0)
                {
                    return Invalid(file, blankLine, "the line is empty");
                }

                var fields = line.Split(',');
                if (columns == null)
                {
                    var problem = ReadHeader(fields, out columns);
                    if (problem != null)
                    {
                        return Invalid(file, lineNumber, problem);
                    }

                    continue;
                }

                var rowProblem = ParseRow(fields, columns, out var candle) ?? CandleFileRules.CheckRow(candle, previousTime, file);
                if (rowProblem != null)
                {
                    return Invalid(file, lineNumber, rowProblem);
                }

                candles.Add(candle);
                previousTime = candle.Time;
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
        {
            return Error.NotFound("candleFile.notFound", "The file " + file.Name + " does not exist.");
        }

        if (columns == null)
        {
            return Invalid(file, 1, "the header row is missing");
        }

        return Result.Success<IReadOnlyList<Candle>>(candles);
    }

    /// <summary>Finds the required columns by name.</summary>
    /// <returns>Null when all are there, otherwise what is wrong with the header.</returns>
    private static string? ReadHeader(string[] names, out int[] columns)
    {
        columns = new int[Required.Length];
        for (var i = 0; i < Required.Length; i++)
        {
            columns[i] = Array.IndexOf(names, Required[i]);
            if (columns[i] < 0)
            {
                return "the header row has no column " + Required[i];
            }
        }

        return null;
    }

    /// <returns>Null when the row could be read, otherwise what is wrong with it.</returns>
    private static string? ParseRow(string[] fields, int[] columns, out Candle candle)
    {
        candle = default;

        foreach (var column in columns)
        {
            if (column >= fields.Length)
            {
                return "the row has fewer columns than the header";
            }

            if (fields[column].Length == 0)
            {
                return "the column " + Required[Array.IndexOf(columns, column)] + " is empty";
            }
        }

        if (!DateTimeOffset.TryParseExact(fields[columns[0]], "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var timestamp))
        {
            return "the timestamp is not an ISO 8601 UTC time like 2026-10-01T13:30:00Z";
        }

        var values = new double[5];
        for (var i = 1; i < columns.Length; i++)
        {
            var styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent | NumberStyles.AllowLeadingSign;
            if (!double.TryParse(fields[columns[i]], styles, CultureInfo.InvariantCulture, out values[i - 1]))
            {
                return "the column " + Required[i] + " is not a number";
            }
        }

        candle = new Candle(timestamp.ToUnixTimeSeconds(), values[0], values[1], values[2], values[3], values[4]);
        return null;
    }

    private static Error Invalid(CandleFile file, int line, string problem)
    {
        return Error.InvalidData("candleFile.invalid", file.Name + ", line " + line + ": " + problem);
    }
}
