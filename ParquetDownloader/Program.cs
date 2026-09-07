using System.CommandLine;
using DataBento.Net.History;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ParquetDownloader;
// ReSharper disable AccessToDisposedClosure

var rootCommand = new RootCommand("Download symbol to parquet file")
{
    new Argument<string>("dataset"),
    new Argument<string>("raw_symbol"),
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
var cliResult = rootCommand.Parse(args);
var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddUserSecrets<Program>();
builder.Services.AddTransient<DownloadCmd>();
builder.Services.AddBentoHistoryClient(svc =>
    svc.GetRequiredService<IConfiguration>()["ApiKey"] ?? throw new InvalidProgramException("Missing ApiKey configuration"));
using var app = builder.Build();
rootCommand.SetAction(async (parseResult, cancellationToken) =>
{
    var downloadCmd = app.Services.GetRequiredService<DownloadCmd>();
    await downloadCmd.RunAsync(parseResult.GetRequiredValue<string>("dataset"),
        parseResult.GetRequiredValue<string>("raw_symbol"),
        parseResult.GetRequiredValue<DateTimeOffset>("start"),
        parseResult.GetRequiredValue<DateTimeOffset>("end"),
        parseResult.GetRequiredValue<string>("output-file"),
        parseResult.GetRequiredValue<string>("--symbol-column"), 
        parseResult.GetValue<Dictionary<string,string>?>("--tags"), cancellationToken);
});
await app.StartAsync();
await cliResult.InvokeAsync();
await app.StopAsync();