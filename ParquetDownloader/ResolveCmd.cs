using System.CommandLine;
using System.Text.Json;
using DataBento.Net.Dbn;
using DataBento.Net.History;

namespace ParquetDownloader;

public class ResolveCmd
{
    private readonly BentoHistoryClient _bentoHistoryClient;

    public ResolveCmd(BentoHistoryClient bentoHistoryClient)
    {
        _bentoHistoryClient = bentoHistoryClient;
    }
    public static Command CreateCommand()
    {
        return new Command("resolve", "List all symbols fitting search")
        {
            new Argument<string>("dataset"),
            new Argument<string>("search"),
            new Argument<SymbolType>("symbol-type"),
            new Argument<DateOnly>("date"),
            new Argument<DateOnly?>("end")
            {
                Description = "Optional end date for search"
            },
            new Option<string?>("--out-file")
            {
                Required = false, Description = "Optional output file to write results to"
            },
            new Option<DateOnly?>("--min-expiry")
            {
                Required = false, Description = "Minimum expiry date"
            },
            new Option<DateOnly?>("--max-expiry")
            {
                Required = false, Description = "Maximum expiry date"
            }
        };
    }
    public async Task RunCmdAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        await ResolveAsync(
            parseResult.GetRequiredValue<string>("dataset"),
            parseResult.GetRequiredValue<string>("search"),
            parseResult.GetRequiredValue<SymbolType>("symbol-type"),
            parseResult.GetRequiredValue<DateOnly>("date"),
            parseResult.GetRequiredValue<DateOnly?>("end"),
            parseResult.GetRequiredValue<string?>("--out-file"),
            parseResult.GetRequiredValue<DateOnly?>("--min-expiry"),
            parseResult.GetRequiredValue<DateOnly?>("--max-expiry"),
            cancellationToken);
    }

    private async Task ResolveAsync(string dataset, string querySymbol, SymbolType symbolType, 
        DateOnly date, DateOnly? end, string? outFile, DateOnly? minExpiry, DateOnly? maxExpiry, 
        CancellationToken cancellationToken)
    {
        var symbols = await _bentoHistoryClient.SymbologyResolve(dataset, 
            querySymbol, symbolType, SymbolType.InstrumentId, date, end ?? date.AddDays(1), cancellationToken);
        Console.WriteLine($"Resolved {querySymbol} found {symbols.Result.Count} raw symbols, not found {symbols.NotFound.Count}");
        var rawSymbols = symbols.Result.Keys.ToList();
        if (minExpiry != null)
        {
            var minExpiryPattern = minExpiry.Value.ToString("yyMMdd");
            rawSymbols = rawSymbols.Where(x => String.Compare(x.Substring(6,6), minExpiryPattern, StringComparison.Ordinal) >= 0).ToList();
        }
        if (maxExpiry != null)
        {
            var maxExpiryPattern = maxExpiry.Value.ToString("yyMMdd");
            rawSymbols = rawSymbols.Where(x => String.Compare(x.Substring(6,6), maxExpiryPattern, StringComparison.Ordinal) <= 0).ToList();
        }
        Console.WriteLine(JsonSerializer.Serialize(rawSymbols));
        if(outFile == null)
            return;
        await using var writer = new StreamWriter(outFile);
        foreach(var symbol in rawSymbols)
        {
            await writer.WriteLineAsync(symbol);
        }
    }
}