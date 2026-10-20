using DataBento.Net.Dbn;
using DataBento.Net.Dbn.SchemaRecords;
using DataBento.Net.History;
using DataBento.Net.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataBento.Example;

public class TimeSeriesGetRange
{
    private const string Dataset = "XEUR.EOBI"; //"OPRA.PILLAR";
    private static readonly SchemaId SchemaId = SchemaId.Bbo1S;
    private const string Symbols = "BAY SI 20261120 PS AM C 48.50 0";
    public static void Run()
    {
        TimeSeriesGetRangeExample().GetAwaiter().GetResult();
    }
    public static async Task TimeSeriesGetRangeExample()
    { 
        var configuration = new ConfigurationBuilder().AddUserSecrets<TimeSeriesGetRange>().Build();
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Debug);
        });
        serviceCollection.AddBentoHistoryClient(_ =>
            configuration["ApiKey"] ?? throw new InvalidProgramException("Missing ApiKey configuration"));
        var serviceProvider = serviceCollection.BuildServiceProvider();
        var client = serviceProvider.GetRequiredService<BentoHistoryClient>();
        var (metadata, records) = await client.TimeSeriesGetRange<Bbo1Struct>(Dataset, SchemaId, 
            new DateTime(2026,10,14, 14,0,0, DateTimeKind.Utc),
            new DateTime(2026,10,14, 16,0,0, DateTimeKind.Utc), 
            Symbols, SymbolType.RawSymbol, 100);
        Console.WriteLine(metadata);
        foreach (var bbo in records)
        {
            Console.WriteLine(
                $"{TimestampUtils.UnixNanoToDateTime(bbo.TsRecv):O} {bbo.Header.InstrumentId} {bbo.Header.PublisherId} " +
                $"Bid: {bbo.BidDecimal}@{bbo.BidSz00} / Ask: {bbo.AskDecimal}@{bbo.AskSz00}");
        }
    }
}