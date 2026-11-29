using LetsTalk.Server.Configuration;
using LetsTalk.Server.LinkPreview;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;
using System.Globalization;

using var host = CreateDefaultBuilder().Build();
await host.RunAsync();

// https://thecodeblogger.com/2021/05/04/how-to-use-appsettings-json-config-file-with-net-console-applications/
static IHostBuilder CreateDefaultBuilder()
{
    return Host.CreateDefaultBuilder()
        .ConfigureAppConfiguration((context, app) =>
        {
            app.AddJsonFile(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json"),
                optional: false);
            app.AddJsonFile(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"appsettings.{context.HostingEnvironment.EnvironmentName}.json"),
                optional: true);
            app.AddLetsTalkEnvironmentVariables();
        })
        .ConfigureServices((context, services) => services.AddLinkPreviewServices(context.Configuration))
        .UseSerilog((context, loggerConfig) =>
        {
            loggerConfig
                .ReadFrom.Configuration(context.Configuration)
                .Enrich.FromLogContext()
                .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);
        });
}