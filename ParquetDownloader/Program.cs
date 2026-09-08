using System.CommandLine;
using DataBento.Net.Dbn;
using DataBento.Net.History;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ParquetDownloader;
// ReSharper disable AccessToDisposedClosure

var rootCommand = new RootCommand();
var downloadCmd = DownloadCmd.CreateCommand();
rootCommand.Add(downloadCmd);
var resolveCmd = ResolveCmd.CreateCommand();
rootCommand.Add(resolveCmd);
var cliResult = rootCommand.Parse(args);
var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddUserSecrets<Program>();
builder.Services.AddTransient<DownloadCmd>();
builder.Services.AddTransient<ResolveCmd>();
builder.Services.AddBentoHistoryClient(svc =>
    svc.GetRequiredService<IConfiguration>()["ApiKey"] ?? throw new InvalidProgramException("Missing ApiKey configuration"));
using var app = builder.Build();
downloadCmd.SetAction((parseResult, cancellationToken) 
    => app.Services.GetRequiredService<DownloadCmd>().RunCmdAsync(parseResult, cancellationToken));
resolveCmd.SetAction((parseResult, cancellationToken)
    => app.Services.GetRequiredService<ResolveCmd>().RunCmdAsync(parseResult, cancellationToken));
await app.StartAsync();
await cliResult.InvokeAsync();
await app.StopAsync();