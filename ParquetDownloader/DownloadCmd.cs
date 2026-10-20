using System.CommandLine;
using System.Runtime.InteropServices;
using Apache.Arrow.Types;
using DataBento.Net.Dbn;
using DataBento.Net.Dbn.SchemaRecords;
using DataBento.Net.History;
using DataBento.Net.Utils;
using ParquetSharp;

namespace ParquetDownloader;

public class DownloadCmd
{
    private const int MaxGroupSize = 100_000;
    private readonly BentoHistoryClient _bentoHistoryClient;
    private static readonly string[] ValueColumns = ["bid", "ask", "last", "bidvol", "askvol", "lastvol"];

    public DownloadCmd(BentoHistoryClient bentoHistoryClient)
    {
        _bentoHistoryClient = bentoHistoryClient;
    }

    public static Command CreateCommand()
    {
        return new Command("download", "Download time series data to parquet file")
        {
            new Argument<string>("dataset"),
            new Argument<string>("raw_symbol")
            {
                Description = "The raw symbol to download, or path to csv file with symbols"
            },
            new Argument<DateTimeOffset>("start"),
            new Argument<DateTimeOffset>("end"),
            new Argument<string>("output-file"),
            new Option<Dictionary<string,string>?>("--tags")
            {
                Required = false, Description = "Fixed tags CSV to add to the file",
                CustomParser = x => x.Tokens[0].Value.Split(',')
                    .Select(y => y.Split('=')).ToDictionary(y => y[0], y => y[1])
            },
            new Option<string>("--symbol-column")
            {
                Required = false, Description = "The column name for symbol", DefaultValueFactory = _ => "symbol"
            }
        };
    }
    
    public async Task RunCmdAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        await RunAsync(
            parseResult.GetRequiredValue<string>("dataset"),
            parseResult.GetRequiredValue<string>("raw_symbol"),
            parseResult.GetRequiredValue<DateTimeOffset>("start"),
            parseResult.GetRequiredValue<DateTimeOffset>("end"),
            parseResult.GetRequiredValue<string>("output-file"),
            parseResult.GetRequiredValue<string>("--symbol-column"), 
            parseResult.GetValue<Dictionary<string,string>?>("--tags"), cancellationToken);
    }

    private async Task RunAsync(string dataset, string querySymbol, DateTimeOffset start, DateTimeOffset end, string outputFile,
        string symbolColumn, Dictionary<string, string>? fixedTags, CancellationToken cancellationToken)
    {
        
        if (querySymbol.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = await File.ReadAllLinesAsync(querySymbol, cancellationToken);
            var symbols = lines.Select(x => x.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
            if (symbols.Length == 0)
                throw new InvalidOperationException("No symbols found in CSV file");
            querySymbol = string.Join(",", symbols);
        }
        
        var (metadata, records) = await _bentoHistoryClient.TimeSeriesGetRange<Bbo1Struct>(dataset, SchemaId.Cbbo1S, 
            start.UtcDateTime, end.UtcDateTime, querySymbol, SymbolType.RawSymbol, null, cancellationToken);
        if(metadata.Mappings.Length == 0)
            throw new InvalidOperationException("Expected at least one mapping for the symbol");
        var resolver = new InstrumentIdResolver(metadata);
        var columns = ((fixedTags?.Keys ?? Enumerable.Empty<string>()).Append(symbolColumn)
                .Select(x => new Column(typeof(string), x)))
            .Append(new Column(typeof(long), "time", LogicalType.Timestamp(true, ParquetSharp.TimeUnit.Nanos)))
            .Concat(ValueColumns.Select(x => new Column(typeof(double?), x))).ToArray();
        using var fileWriter = new ParquetFileWriter(outputFile, columns, Compression.Zstd);
        var i = 0;
        var recordSpan = CollectionsMarshal.AsSpan(records);
        while (i < recordSpan.Length)
        {
            var groupSize = Math.Min(MaxGroupSize, recordSpan.Length - i);
            WriteGroup(recordSpan.Slice(i, groupSize), fileWriter, resolver, fixedTags);
            i += groupSize;
        }
    }
    private void WriteGroup(ReadOnlySpan<Bbo1Struct> records, ParquetFileWriter fileWriter, 
        InstrumentIdResolver resolver, Dictionary<string, string>? fixedTags)
    {
        var length = records.Length;
        var times = new long[records.Length];
        var values = ValueColumns.Select(_ => new double?[length]).ToArray();
        var rawSymbols = new string[length];
        var i = 0;
        foreach (var bbo in records)
        {
            var t = bbo.TsRecv;
            times[i] = (long) t;
            rawSymbols[i] = resolver.Resolve(bbo.InstrumentId, t);
            if (bbo.BidPx00 != long.MaxValue)
            {
                values[0][i] = bbo.BidDouble;
                values[3][i] = bbo.BidSz00;
            }
            if (bbo.AskPx00 != long.MaxValue)
            {
                values[1][i] = bbo.AskDouble;
                values[4][i] = bbo.AskSz00;
            }
            if (bbo.Size > 0 && bbo.Price != long.MaxValue)
            {
                values[2][i] = bbo.PriceDouble;
                values[5][i] = bbo.Size;
            }
            i++;
        }
        using var groupWriter = fileWriter.AppendRowGroup();
        if (fixedTags != null)
        {
            foreach(var (_, value) in fixedTags)
            {
                WriteFixed(value, groupWriter, length);
            }
        }
        WriteValues(rawSymbols, groupWriter);
        WriteValues(times, groupWriter);
        foreach(var array in values)
        {
            WriteValues(array, groupWriter);
        }
    }
    private void WriteValues<T>(T[] values, RowGroupWriter groupWriter)
    {
        using var colWriter = groupWriter.NextColumn();
        using var writer = colWriter.LogicalWriter<T>();
        writer.WriteBatch(values);
    }
    private void WriteFixed(string value, RowGroupWriter groupWriter, int length)
    {
        using var colWriter = groupWriter.NextColumn();
        using var writer = colWriter.LogicalWriter<string>();
        var values = new string[length];
        values.AsSpan().Fill(value);
        writer.WriteBatch(values);
    }
}