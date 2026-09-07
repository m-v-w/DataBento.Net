using CommunityToolkit.HighPerformance.Buffers;
using DataBento.Net.Dbn;
using DataBento.Net.Dbn.SchemaRecords;
using DataBento.Net.History;
using DataBento.Net.Utils;
using ParquetSharp;

namespace ParquetDownloader;

public class DownloadCmd
{
    private readonly BentoHistoryClient _bentoHistoryClient;

    public DownloadCmd(BentoHistoryClient bentoHistoryClient)
    {
        _bentoHistoryClient = bentoHistoryClient;
    }

    public async Task RunAsync(string dataset, string querySymbol, DateTimeOffset start, DateTimeOffset end, string outputFile,
        string symbolColumn, Dictionary<string, string>? fixedTags, CancellationToken cancellationToken)
    {
        var (metadata, records) = await _bentoHistoryClient.TimeSeriesGetRange<Bbo1Struct>(dataset, SchemaId.Cbbo1S, 
            start.UtcDateTime, end.UtcDateTime, querySymbol, SymbolType.RawSymbol, null, cancellationToken);
        if(metadata.Mappings.Length != 1)
            throw new InvalidOperationException("Expected exactly one mapping for the symbol");
        var rawSymbol = metadata.Mappings[0].RawSymbol;
        /*(ulong Start, ulong End)[] intervals = metadata.Mappings[0].Intervals.OrderBy(x => x.StartDate)
            .Select(x => (TimestampUtils.DateTimeToUnixNano(x.StartDate.ToDateTime(TimeOnly.MinValue)),
                TimestampUtils.DateTimeToUnixNano(x.EndDate.ToDateTime(TimeOnly.MaxValue)))).ToArray();
        var intervalIndex = 0;*/
        var i = 0;
        var times = new long[records.Count];
        var values = Enumerable.Range(0,6).Select(_ => new double?[records.Count]).ToArray();
        foreach (var bbo in records)
        {
            var t = bbo.TsRecv;
            times[i] = (long) t;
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
        var length = i;
        var fixedColumns = (fixedTags?.Keys ?? Enumerable.Empty<string>()).Append(symbolColumn)
            .Select(x => new Column(typeof(string), x)).ToArray();
        var valueColumns = new [] {"bid", "ask", "last", "bidvol", "askvol", "lastvol"}
            .Select(x => new Column(typeof(double?), x)).ToArray();
        
        using var fileWriter = new ParquetFileWriter(outputFile, fixedColumns.Append(new Column(typeof(long), "time"))
            .Concat(valueColumns).ToArray(), Compression.Zstd);
        using var groupWriter = fileWriter.AppendRowGroup();
        if (fixedTags != null)
        {
            foreach(var (_, value) in fixedTags)
            {
                WriteFixed(value, groupWriter, length);
            }
        }
        WriteFixed(rawSymbol, groupWriter, length);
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