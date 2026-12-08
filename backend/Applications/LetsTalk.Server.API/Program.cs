using LetsTalk.Server.Configuration;
using LetsTalk.Server.API;
using LetsTalk.Server.API.GraphQL;
using LetsTalk.Server.API.Middleware;
using LetsTalk.Server.Configuration.Validation;
using LetsTalk.Server.Telemetry.AgnosticServices;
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

await builder.Services.AddApiServices(builder.Configuration, builder.Environment.IsDevelopment());

builder.Host.UseSerilog((context, loggerConfig) =>
{
    loggerConfig
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .ReadFrom.Configuration(context.Configuration);
});

var app = builder.Build();

app.UseCustomExceptionHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("all");

app.UseRouting();

app.UseJwtMiddleware();

app.UseSerilogRequestLogging();

app.UseHttpsRedirection();

app.MapControllers();
app.MapGraphQLApi();

app.UseTelemetryFlush(builder.Configuration);

// Runs the service, or the schema command when one is given
return await app.RunWithGraphQLCommandsAsync(args);