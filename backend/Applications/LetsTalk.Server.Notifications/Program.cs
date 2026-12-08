using LetsTalk.Server.Configuration;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Notifications;
using Serilog;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json"), optional: false)
    .AddJsonFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"appsettings.{builder.Environment.EnvironmentName}.json"), optional: true)
    .AddLetsTalkEnvironmentVariables();

if (args.IsGraphQLCommand())
{
    // The schema exists in GraphQL mode only, so the export selects it itself (spec 007, D10)
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [ApiModes.Key] = ApiModes.GraphQL });
}

builder.Services.AddNotificationsServices(builder.Configuration, builder.Environment.IsDevelopment());

builder.Host.UseSerilog((context, loggerConfig) =>
{
    loggerConfig
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .ReadFrom.Configuration(context.Configuration);
});

var app = builder.Build();

app.UseCors("all");

app.UseSerilogRequestLogging();

app.MapNotificationsEndpoint();

// Runs the service, or the schema command when one is given
return await app.RunWithGraphQLCommandsAsync(args);
